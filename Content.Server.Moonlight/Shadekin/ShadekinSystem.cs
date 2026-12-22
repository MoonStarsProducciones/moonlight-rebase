using System;
using System.Collections.Generic;
using System.Linq;
using Content.Server.Chat.Managers;
using Content.Shared.Alert;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Moonlight.LightDetection;
using Content.Shared.Moonlight.Shadekin;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NightVision;
using Content.Shared.Overlays;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Moonlight.Shadekin;

public sealed partial class ShadekinSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedNightVisionSystem _nightVision = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    public static readonly TimeSpan DarkHealInterval = TimeSpan.FromSeconds(0.5);
    public static readonly TimeSpan LowHealInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan DangerousDamageInterval = TimeSpan.FromSeconds(1);

    [SubscribeLocalEvent]
    private void OnStartup(Entity<ShadekinComponent> ent, ref ComponentStartup args)
    {
        // BaseSpeciesMobOrganic already has PassiveDamage regeneration. Shadekin state effects own the healing instead.
        if (HasComp<PassiveDamageComponent>(ent))
            RemComp<PassiveDamageComponent>(ent);

        ent.Comp.CurrentState = ShadekinState.Normal;

        // Stagger initial timers so multiple Shadekin do not scan or apply effects on the same tick.
        var updateCooldown = ent.Comp.UpdateCooldown > TimeSpan.Zero
            ? ent.Comp.UpdateCooldown
            : TimeSpan.FromSeconds(1);
        ent.Comp.NextUpdate = _timing.CurTime + _random.Next(updateCooldown);
        ent.Comp.NextEffect = _timing.CurTime + _random.Next(DarkHealInterval);

        DirtyField(ent.Owner, ent.Comp, nameof(ShadekinComponent.CurrentState));

        _nightVision.SetEnabled(ent.Owner, false);
        _alerts.ShowAlert(ent.Owner, ent.Comp.ShadekinAlert, (short)ent.Comp.CurrentState);
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnShadekinAlert(Entity<ShadekinComponent> ent, ref ShadekinAlertEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<ActorComponent>(ent.Owner, out var actor))
        {
            var msg = Loc.GetString("shadekin-alert-" + (short)ent.Comp.CurrentState);
            _chatManager.ChatMessageToOne(ChatChannel.Notifications, msg, msg, EntityUid.Invalid, false, actor.PlayerSession.Channel);
        }

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnRefreshMovementSpeedModifiers(Entity<ShadekinComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.CurrentState is ShadekinState.High or ShadekinState.Dangerous)
            args.ModifySpeed(1f, 0.6f);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ShadekinComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            if (curTime >= component.NextUpdate)
            {
                var cooldown = component.UpdateCooldown > TimeSpan.Zero
                    ? component.UpdateCooldown
                    : TimeSpan.FromSeconds(1);
                component.NextUpdate = curTime + cooldown;

                var lightExposure = GetLightExposure(uid);
                var newState = ResolveState(component.Thresholds, lightExposure);
                if (newState != component.CurrentState)
                    SetState(uid, component, newState, curTime);
            }

            ApplyStateEffects(uid, component, curTime);
        }
    }

    private void SetState(EntityUid uid, ShadekinComponent component, ShadekinState newState, TimeSpan curTime)
    {
        component.CurrentState = newState;
        component.NextEffect = curTime;
        DirtyField(uid, component, nameof(ShadekinComponent.CurrentState));
        _alerts.ShowAlert(uid, component.ShadekinAlert, (short)newState);
        _nightVision.SetEnabled(uid, newState == ShadekinState.Dark);
        _movementSpeed.RefreshMovementSpeedModifiers(uid);
    }

    private void ApplyStateEffects(EntityUid uid, ShadekinComponent component, TimeSpan curTime)
    {
        var interval = component.CurrentState switch
        {
            ShadekinState.Dark => DarkHealInterval,
            ShadekinState.Low => LowHealInterval,
            ShadekinState.Dangerous => DangerousDamageInterval,
            _ => TimeSpan.Zero,
        };

        if (interval == TimeSpan.Zero || curTime < component.NextEffect)
            return;

        component.NextEffect = curTime + interval;

        if (!TryComp<DamageableComponent>(uid, out var damageable) ||
            !TryComp<MobStateComponent>(uid, out var mobState))
        {
            return;
        }

        switch (component.CurrentState)
        {
            case ShadekinState.Dark:
                // AllowRevives is false for Shadekin so healing a dead body does not bring it back.
                if (mobState.CurrentState is MobState.Alive or MobState.Critical or MobState.Dead)
                    _damageable.ChangeDamage((uid, damageable), CreateHealDamage(), true, false);
                break;
            case ShadekinState.Low:
                if (mobState.CurrentState == MobState.Alive)
                    _damageable.ChangeDamage((uid, damageable), CreateHealDamage(), true, false);
                break;
            case ShadekinState.Dangerous:
                if (mobState.CurrentState is MobState.Alive or MobState.Critical or MobState.Dead)
                    _damageable.ChangeDamage((uid, damageable), CreateHeatDamage(), true, false);
                break;
        }
    }

    private static DamageSpecifier CreateHealDamage()
    {
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Blunt", -0.05f);
        damage.DamageDict.Add("Piercing", -0.05f);
        damage.DamageDict.Add("Slash", -0.05f);
        damage.DamageDict.Add("Heat", -0.07f);
        return damage;
    }

    private static DamageSpecifier CreateHeatDamage()
    {
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Heat", 1f);
        return damage;
    }

    public static ShadekinState ResolveState(IReadOnlyDictionary<FixedPoint2, ShadekinState> thresholds, float lightExposure)
    {
        foreach (var (threshold, state) in thresholds.OrderByDescending(pair => pair.Key))
        {
            if (lightExposure >= threshold.Float())
                return state;
        }

        return ShadekinState.Dark;
    }

    public float GetLightExposure(EntityUid uid, bool uncapped = false)
    {
        var cap = float.PositiveInfinity;
        if (!uncapped &&
            TryComp<ShadekinComponent>(uid, out var shadekin) &&
            shadekin.Thresholds.Count > 0)
        {
            var maxThreshold = shadekin.Thresholds.Keys.Max().Float();
            if (maxThreshold > 0f)
                cap = maxThreshold;
        }

        var illumination = 0f;
        var ourCoords = _transform.GetMapCoordinates(uid);
        var lightQuery = EntityQueryEnumerator<PointLightComponent>();
        while (lightQuery.MoveNext(out var lightUid, out var light))
        {
            // Only isotropic point light attenuation are to be evaluated.
            if (!light.Enabled || light.Radius < 1f || light.Energy <= 0f)
                continue;

            if (HasComp<DarkLightComponent>(lightUid))
                continue;

            if (IsLightOccludedByContainers(uid, lightUid))
                continue;

            var effectiveLight = GetEffectiveLightOwner(lightUid);
            var lightCoords = _transform.GetMapCoordinates(effectiveLight);
            if (lightCoords.MapId != ourCoords.MapId)
                continue;

            var distance = (ourCoords.Position - lightCoords.Position).Length();
            if (distance >= light.Radius)
                continue;

            if (!_examine.InRangeUnOccluded(lightCoords, ourCoords, light.Radius, null))
                continue;

            var denominator = distance / light.Radius;
            var attenuation = 1f - denominator * denominator;
            if (attenuation <= 0f)
                continue;

            illumination += light.Energy * attenuation * attenuation;
            if (illumination >= cap)
                return illumination;
        }

        return illumination;
    }

    private EntityUid GetEffectiveLightOwner(EntityUid lightUid)
    {
        var current = lightUid;
        while (current.IsValid() &&
               _container.TryGetContainingContainer((current, null, null), out var container) &&
               container.Owner != current)
        {
            current = container.Owner;
        }

        return current;
    }

    private bool IsLightOccludedByContainers(EntityUid target, EntityUid light)
    {
        if (!_container.IsEntityOrParentInContainer(target) &&
            !_container.IsEntityOrParentInContainer(light))
        {
            return false;
        }

        var targetChain = _container.GetContainingContainers((target, Transform(target))).ToList();
        var lightChain = _container.GetContainingContainers((light, Transform(light))).ToList();

        foreach (var container in lightChain)
        {
            if (targetChain.Contains(container))
                break;

            if (container.OccludesLight)
                return true;
        }

        foreach (var container in targetChain)
        {
            if (lightChain.Contains(container))
                break;

            if (container.OccludesLight)
                return true;
        }

        return false;
    }
}
