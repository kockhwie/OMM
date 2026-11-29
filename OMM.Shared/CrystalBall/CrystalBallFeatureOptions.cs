namespace OMM.Shared.CrystalBall;

public sealed class CrystalBallFeatureOptions
{
    public const string SectionName = "CrystalBall:Feature";

    public bool Enabled { get; set; } = true;
    public bool KillSwitchActive { get; set; }

    public bool IsEnabled => Enabled && !KillSwitchActive;
}
