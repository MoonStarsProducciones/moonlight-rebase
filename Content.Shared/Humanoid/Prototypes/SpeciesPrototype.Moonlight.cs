using Content.Common.Moonlight.Humanoid;

namespace Content.Shared.Humanoid.Prototypes;

public sealed partial class SpeciesPrototype
{
    [DataField]
    public EyeColorationMethod EyeColoration { get; private set; } = EyeColorationMethod.Default;
}
