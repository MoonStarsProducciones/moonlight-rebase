// SPDX-License-Identifier: MIT

using Content.Shared.Examine;
using Content.Shared.Moonlight.LightDetection;
using Content.Shared.Moonlight.LightExposure;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Moonlight.LightExposure;

/// <summary>
/// Measures ambient light exposure for entities with <see cref="LightExposureComponent"/>.
/// </summary>
public sealed partial class LightExposureSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    private static readonly TimeSpan DefaultUpdateCooldown = TimeSpan.FromSeconds(1);
    private const float LightLookupRange = 15f;

    private readonly HashSet<Entity<PointLightComponent>> _lightLookupBuffer = [];
    private readonly HashSet<Entity<ContainerManagerComponent>> _containerManagerLookupBuffer = [];

    [SubscribeLocalEvent]
    private void OnStartup(Entity<LightExposureComponent> ent, ref ComponentStartup args)
    {
        // Stagger the initial scan so entities do not all scan light sources on the same tick.
        ent.Comp.NextUpdate = _timing.CurTime + _random.Next(GetUpdateCooldown(ent.Comp));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<LightExposureComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            if (curTime < component.NextUpdate)
                continue;

            component.NextUpdate = curTime + GetUpdateCooldown(component);

            var lightExposure = ScanLightExposure(uid, component.MaxTrackedExposure);
            component.CurrentLightExposure = lightExposure;

            var ev = new LightExposureUpdatedEvent(lightExposure);
            RaiseLocalEvent(uid, ref ev);
        }
    }

    private static TimeSpan GetUpdateCooldown(LightExposureComponent component)
    {
        return component.UpdateCooldown > TimeSpan.Zero
            ? component.UpdateCooldown
            : DefaultUpdateCooldown;
    }

    /// <summary>
    /// Measures the current light exposure at an entity's position.
    /// </summary>
    public float MeasureLightExposure(EntityUid uid, float cap = float.PositiveInfinity)
    {
        return ScanLightExposure(uid, cap);
    }

    /// <summary>
    /// Sets the early-exit cap used by the component's periodic scans.
    /// </summary>
    public void SetMaxTrackedExposure(Entity<LightExposureComponent?> ent, float maxTrackedExposure)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.MaxTrackedExposure = maxTrackedExposure;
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
            // Opaque containers block their contents unless the target is inside the same container.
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
