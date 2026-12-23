namespace GmToUnity.Core.Exporting;

public sealed class UnityExportResult
{
    public string OutputDirectory { get; init; } = string.Empty;
    public string ProjectIrJsonPath { get; init; } = string.Empty;
    public int SpritesCopied { get; set; }
    public int SoundsCopied { get; set; }
    public int FontsCopied { get; set; }
    public int ShadersExported { get; set; }
    public int FallbackShadersGenerated { get; set; }
    public int ScriptsWritten { get; set; }
    public int StubScriptsGenerated { get; set; }
    public int RuntimeFilesWritten { get; set; }
    public int EditorFilesWritten { get; set; }
    public List<string> Warnings { get; } = [];
}
