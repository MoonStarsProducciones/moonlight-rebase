using Robust.Shared.Serialization;

namespace Content.Shared.Moonlight.Shadekin;

[Serializable, NetSerializable]
public enum ShadekinLightExposureState : byte
{
    Dark = 0,
    Low = 1,
    Normal = 2,
    High = 3,
    Dangerous = 4,
}
