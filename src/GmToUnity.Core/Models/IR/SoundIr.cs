namespace GmToUnity.Core.Models.IR;

public sealed class SoundIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public string? SoundFileName { get; set; }
    public string? RelativeAudioPath { get; set; }
    public bool ExistsOnDisk { get; set; }
    public float Volume { get; set; } = 1.0f;
    public bool Preload { get; set; } = true;
    public int AudioType { get; set; }
    public int SampleRate { get; set; } = 44100;
    public int BitRate { get; set; } = 128;
    public int BitDepth { get; set; } = 1;
    public int Compression { get; set; }
    public float Duration { get; set; }
    public string? AudioGroupName { get; set; }
}
