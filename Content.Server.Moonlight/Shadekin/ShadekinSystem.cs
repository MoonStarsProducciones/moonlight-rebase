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
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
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
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    public static readonly TimeSpan DarkHealInterval = TimeSpan.FromSeconds(0.5);
    public static readonly TimeSpan LowHealInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan DangerousDamageInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan DefaultLightExposureCooldown = TimeSpan.FromSeconds(1);
    private const float LightLookupRange = 15f;

    private readonly HashSet<Entity<PointLightComponent>> _lightLookupBuffer = [];
    private readonly HashSet<Entity<ContainerManagerComponent>> _containerManagerLookupBuffer = [];

    [SubscribeLocalEvent]
    private void OnStartup(Entity<ShadekinComponent> ent, ref ComponentStartup args)
    {
        // BaseSpeciesMobOrganic already has PassiveDamage regeneration. Shadekin state effects own the healing instead.
        if (HasComp<PassiveDamageComponent>(ent))
            RemComp<PassiveDamageComponent>(ent);

        ent.Comp.CurrentLightExposureState = ShadekinLightExposureState.Normal;

        // Stagger initial timers so multiple Shadekin do not scan or apply effects on the same tick.
        ent.Comp.NextLightExposureUpdate = _timing.CurTime + _random.Next(GetUpdateCooldown(ent.Comp));
        ent.Comp.NextLightExposureStateEffect = _timing.CurTime + _random.Next(DarkHealInterval);

        DirtyField(ent.Owner, ent.Comp, nameof(ShadekinComponent.CurrentLightExposureState));

        _nightVision.SetEnabled(ent.Owner, false);
        _alerts.ShowAlert(ent.Owner, ent.Comp.ShadekinAlert, (short)ent.Comp.CurrentLightExposureState);
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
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
            if (curTime >= component.NextLightExposureUpdate)
            {
                component.NextLightExposureUpdate = curTime + GetUpdateCooldown(component);

                var lightExposure = GetLightExposure((uid, component));
                var newState = ResolveState(component.LightExposureThresholds, lightExposure);
                if (newState != component.CurrentLightExposureState)
                    SetState(uid, component, newState, curTime);
            }

            ApplyStateEffects(uid, component, curTime);
        }
    }

    private static TimeSpan GetUpdateCooldown(ShadekinComponent component)
    {
        return component.UpdateLightExposureCooldown > TimeSpan.Zero
            ? component.UpdateLightExposureCooldown
            : DefaultLightExposureCooldown;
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

        return ScanLightExposure(ent.Owner, GetMaxThreshold(ent.Comp.LightExposureThresholds));
    }

    public float GetTotalLightExposure(EntityUid uid)
    {
        return ScanLightExposure(uid, float.PositiveInfinity);
    }

    private static float GetMaxThreshold(SortedDictionary<FixedPoint2, ShadekinLightExposureState> thresholds)
    {
        if (thresholds.Count == 0)
            return float.PositiveInfinity;

        var maxThreshold = thresholds.Keys.Max().Float();
        return maxThreshold > 0f ? maxThreshold : float.PositiveInfinity;
    }

    private float ScanLightExposure(EntityUid uid, float cap)
    {
        var illumination = 0f;
        var targetCoords = _transform.GetMapCoordinates(uid);

        _lightLookupBuffer.Clear();
        _lookup.GetEntitiesInRange(targetCoords, LightLookupRange, _lightLookupBuffer, LookupFlags.Uncontained);
        foreach (var (lightUid, light) in _lightLookupBuffer)
        {
            if (AccumulateLight(uid, targetCoords, lightUid, light, cap, ref illumination))
                return illumination;
        }

        // Contained entities are not in the lookup broadphase, so scan nearby containers for held or stored lights.
        _containerManagerLookupBuffer.Clear();
        _lookup.GetEntitiesInRange(targetCoords, LightLookupRange, _containerManagerLookupBuffer, LookupFlags.Uncontained);
        foreach (var entry in _containerManagerLookupBuffer)
        {
            if (AccumulateContainedLights(uid, targetCoords, entry.Comp, cap, ref illumination))
                return illumination;
        }

        return illumination;
    }

    private bool AccumulateContainedLights(
        EntityUid target,
        MapCoordinates targetCoords,
        ContainerManagerComponent manager,
        float cap,
        ref float illumination)
    {
        foreach (var container in manager.Containers.Values)
        {
            // Opaque containers block their contents unless the Shadekin is inside the same container.
            if (container.OccludesLight && !IsContainedIn(target, container))
                continue;

            foreach (var contained in container.ContainedEntities)
            {
                if (TryComp<PointLightComponent>(contained, out var light) &&
                    AccumulateLight(target, targetCoords, contained, light, cap, ref illumination))
                {
                    return true;
                }

                if (TryComp<ContainerManagerComponent>(contained, out var nestedManager) &&
                    AccumulateContainedLights(target, targetCoords, nestedManager, cap, ref illumination))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool AccumulateLight(
        EntityUid target,
        MapCoordinates targetCoords,
        EntityUid lightUid,
        PointLightComponent light,
        float cap,
        ref float illumination)
    {
        if (!light.Enabled || light.Radius < 1f || light.Energy <= 0f)
            return false;

        if (HasComp<DarkLightComponent>(lightUid))
            return false;

        var effectiveLight = GetEffectiveLightOwner(lightUid);
        var lightCoords = _transform.GetMapCoordinates(effectiveLight);
        if (lightCoords.MapId != targetCoords.MapId)
            return false;

        var distance = (targetCoords.Position - lightCoords.Position).Length();
        if (distance >= light.Radius)
            return false;

        if (IsLightOccludedByContainers(target, lightUid))
            return false;

        if (!_examine.InRangeUnOccluded(lightCoords, targetCoords, light.Radius, null))
            return false;

        var denominator = distance / light.Radius;
        var attenuation = 1f - denominator * denominator;
        if (attenuation <= 0f)
            return false;

        illumination += light.Energy * attenuation * attenuation;
        return illumination >= cap;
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

    private bool IsContainedIn(EntityUid entity, BaseContainer container)
    {
        var child = entity;
        var parent = Transform(entity).ParentUid;
        while (parent.IsValid())
        {
            if (_container.TryGetContainingContainer(parent, child, out var current) &&
                ReferenceEquals(current, container))
            {
                return true;
            }

            child = parent;
            parent = Transform(parent).ParentUid;
        }

        return false;
    }

    private bool IsLightOccludedByContainers(EntityUid target, EntityUid light)
    {
        if (!_container.IsEntityOrParentInContainer(target) &&
            !_container.IsEntityOrParentInContainer(light))
        {
            return false;
        }

        var targetNode = target;
        var lightNode = light;
        var targetDepth = GetTransformDepth(target);
        var lightDepth = GetTransformDepth(light);

        while (targetDepth > lightDepth)
        {
            if (StepOccludes(targetNode, out targetNode))
                return true;

            targetDepth--;
        }

        while (lightDepth > targetDepth)
        {
            if (StepOccludes(lightNode, out lightNode))
                return true;

            lightDepth--;
        }

        while (targetNode != lightNode)
        {
            var targetParent = Transform(targetNode).ParentUid;
            var lightParent = Transform(lightNode).ParentUid;

            var targetInContainer = TryGetStepContainer(targetParent, targetNode, out var targetContainer);
            var lightInContainer = TryGetStepContainer(lightParent, lightNode, out var lightContainer);

            // Sharing a container means all outer containers are shared and cannot sit between the two entities.
            if (!(targetInContainer && lightInContainer && ReferenceEquals(targetContainer, lightContainer)))
            {
                if (targetInContainer && targetContainer!.OccludesLight)
                    return true;

                if (lightInContainer && lightContainer!.OccludesLight)
                    return true;
            }

            if (!targetParent.IsValid() || !lightParent.IsValid())
                break;

            targetNode = targetParent;
            lightNode = lightParent;
        }

        return false;
    }

    private int GetTransformDepth(EntityUid uid)
    {
        var depth = 0;
        var parent = Transform(uid).ParentUid;
        while (parent.IsValid())
        {
            depth++;
            parent = Transform(parent).ParentUid;
        }

        return depth;
    }

    private bool StepOccludes(EntityUid node, out EntityUid parent)
    {
        parent = Transform(node).ParentUid;
        return TryGetStepContainer(parent, node, out var container) && container!.OccludesLight;
    }

    private bool TryGetStepContainer(EntityUid parent, EntityUid child, out BaseContainer? container)
    {
        if (!parent.IsValid())
        {
            container = null;
            return false;
        }

        return _container.TryGetContainingContainer(parent, child, out container);
    }
}
