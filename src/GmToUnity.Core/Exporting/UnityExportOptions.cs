namespace GmToUnity.Core.Exporting;

public sealed class UnityExportOptions
{
    public bool IncludeStubScriptsForUntranspiled { get; set; } = true;
    public bool CopySprites { get; set; } = true;
    public bool IncludeUnityBridge { get; set; } = true;
}
