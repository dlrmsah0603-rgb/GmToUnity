namespace GmToUnity.Core.Models.IR;

public sealed class ConversionOptions
{
    public float PixelsPerUnit { get; set; } = 32f;
    public bool UseGmBehaviourBase { get; set; } = true;
    public string TargetUnityVersion { get; set; } = "2022.3-6000";
}
