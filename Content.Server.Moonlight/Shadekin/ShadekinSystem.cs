// SPDX-License-Identifier: LicenseRef-Starlight
// Ported from: https://github.com/MoonStarsProducciones/Moonlight-station/blob/1e029225214dfc5d415a3cea1532d734885f3181/Content.Moonlight.Server/Shadekin/ShadekinSystem.cs

using System.Linq;
using Content.Server.Chat.Managers;
using Content.Server.Moonlight.LightExposure;
using Content.Shared.Alert;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Moonlight.LightExposure;
using Content.Shared.Moonlight.Shadekin;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NightVision;
using Robust.Server.GameObjects;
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
    [Dependency] private LightExposureSystem _lightExposure = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    public static readonly TimeSpan DarkHealInterval = TimeSpan.FromSeconds(0.5);
    public static readonly TimeSpan LowHealInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan DangerousDamageInterval = TimeSpan.FromSeconds(1);

    public override void Initialize()
    {
        base.Initialize();
        UpdatesAfter.Add(typeof(LightExposureSystem));
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<ShadekinComponent> ent, ref ComponentStartup args)
    {
        // BaseSpeciesMobOrganic already has PassiveDamage regeneration. Shadekin state effects own the healing instead.
        if (HasComp<PassiveDamageComponent>(ent))
            RemComp<PassiveDamageComponent>(ent);

        ent.Comp.CurrentLightExposureState = ShadekinLightExposureState.Normal;

        // Stagger the initial effect timer so multiple Shadekin do not apply effects on the same tick.
        ent.Comp.NextLightExposureStateEffect = _timing.CurTime + _random.Next(DarkHealInterval);

        EnsureComp<LightExposureComponent>(ent.Owner);
        _lightExposure.SetMaxTrackedExposure((ent.Owner, null), GetMaxThreshold(ent.Comp.LightExposureThresholds));

        DirtyField(ent.Owner, ent.Comp, nameof(ShadekinComponent.CurrentLightExposureState));

        _nightVision.SetEnabled(ent.Owner, false);
        _alerts.ShowAlert(ent.Owner, ent.Comp.ShadekinAlert, (short)ent.Comp.CurrentLightExposureState);
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnLightExposureUpdatedEvent(Entity<ShadekinComponent> ent, ref LightExposureUpdatedEvent args)
    {
        var newState = ResolveState(ent.Comp.LightExposureThresholds, args.LightExposure);
        if (newState != ent.Comp.CurrentLightExposureState)
            SetState(ent.Owner, ent.Comp, newState, _timing.CurTime);
    }

    [SubscribeLocalEvent]
    private void OnShadekinAlert(Entity<ShadekinComponent> ent, ref ShadekinAlertEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<ActorComponent>(ent.Owner, out var actor))
        {
            var msg = Loc.GetString("shadekin-alert-" + (short)ent.Comp.CurrentLightExposureState);
            _chatManager.ChatMessageToOne(ChatChannel.Notifications, msg, msg, EntityUid.Invalid, false, actor.PlayerSession.Channel);
        }

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnRefreshMovementSpeedModifiers(Entity<ShadekinComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.CurrentLightExposureState is ShadekinLightExposureState.High or ShadekinLightExposureState.Dangerous)
            args.ModifySpeed(1f, 0.6f);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ShadekinComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            ApplyStateEffects(uid, component, curTime);
        }
    }

    private void SetState(EntityUid uid, ShadekinComponent component, ShadekinLightExposureState newState, TimeSpan curTime)
    {
        component.CurrentLightExposureState = newState;
        component.NextLightExposureStateEffect = curTime;
        DirtyField(uid, component, nameof(ShadekinComponent.CurrentLightExposureState));
        _alerts.ShowAlert(uid, component.ShadekinAlert, (short)newState);
        _nightVision.SetEnabled(uid, newState == ShadekinLightExposureState.Dark);
        _movementSpeed.RefreshMovementSpeedModifiers(uid);
    }

    private void ApplyStateEffects(EntityUid uid, ShadekinComponent component, TimeSpan curTime)
    {
        var interval = component.CurrentLightExposureState switch
        {
            ShadekinLightExposureState.Dark => DarkHealInterval,
            ShadekinLightExposureState.Low => LowHealInterval,
            ShadekinLightExposureState.Dangerous => DangerousDamageInterval,
            _ => TimeSpan.Zero,
        };

        if (interval == TimeSpan.Zero || curTime < component.NextLightExposureStateEffect)
            return;

        component.NextLightExposureStateEffect = curTime + interval;

        if (!TryComp<DamageableComponent>(uid, out var damageable) ||
            !TryComp<MobStateComponent>(uid, out var mobState))
        {
            return;
        }

        switch (component.CurrentLightExposureState)
        {
            case ShadekinLightExposureState.Dark:
                // Dark regeneration also applies while Critical or Dead.
                if (mobState.CurrentState is MobState.Alive or MobState.Critical or MobState.Dead)
                    _damageable.ChangeDamage((uid, damageable), CreateHealDamage(), true, false);
                break;
            case ShadekinLightExposureState.Low:
                if (mobState.CurrentState == MobState.Alive)
                    _damageable.ChangeDamage((uid, damageable), CreateHealDamage(), true, false);
                break;
            case ShadekinLightExposureState.Dangerous:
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

    public static ShadekinLightExposureState ResolveState(IReadOnlyDictionary<FixedPoint2, ShadekinLightExposureState> thresholds, float lightExposure)
    {
        foreach (var (threshold, state) in thresholds.OrderByDescending(pair => pair.Key))
        {
            if (lightExposure >= threshold.Float())
                return state;
        }

        return ShadekinLightExposureState.Dark;
    }

    public float GetLightExposure(Entity<ShadekinComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return 0f;

        return _lightExposure.MeasureLightExposure(ent.Owner, GetMaxThreshold(ent.Comp.LightExposureThresholds));
    }

    public float GetTotalLightExposure(EntityUid uid)
    {
        return _lightExposure.MeasureLightExposure(uid);
    }

    private static float GetMaxThreshold(SortedDictionary<FixedPoint2, ShadekinLightExposureState> thresholds)
    {
        if (thresholds.Count == 0)
            return float.PositiveInfinity;

        var maxThreshold = thresholds.Keys.Max().Float();
        return maxThreshold > 0f ? maxThreshold : float.PositiveInfinity;
    }
}
