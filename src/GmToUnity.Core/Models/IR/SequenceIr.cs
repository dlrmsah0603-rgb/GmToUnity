namespace GmToUnity.Core.Models.IR;

public sealed class SequenceIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public float LengthFrames { get; set; } = 60f;

    /// <summary>0 = Oneshot, 1 = Loop, 2 = PingPong.</summary>
    public int PlaybackMode { get; set; }

    public float PlaybackSpeed { get; set; } = 30f;
    public int PlaybackSpeedType { get; set; }
    public float XOrigin { get; set; }
    public float YOrigin { get; set; }
    public List<SequenceTrackIr> Tracks { get; set; } = [];
}

public sealed class SequenceTrackIr
{
    public string Name { get; set; } = string.Empty;
    public string TrackPath { get; set; } = string.Empty;
    public string TrackType { get; set; } = string.Empty;
    public string? TargetAssetName { get; set; }
    public List<SequenceVec2KeyframeIr> PositionKeyframes { get; set; } = [];
    public List<SequenceVec2KeyframeIr> ScaleKeyframes { get; set; } = [];
    public List<SequenceScalarKeyframeIr> RotationKeyframes { get; set; } = [];
    public List<SequenceScalarKeyframeIr> AlphaKeyframes { get; set; } = [];
}

public sealed class SequenceVec2KeyframeIr
{
    public float Frame { get; set; }
    public float TimeSeconds { get; set; }
    public float GmsX { get; set; }
    public float GmsY { get; set; }
    public float UnityX { get; set; }
    public float UnityY { get; set; }
}

public sealed class SequenceScalarKeyframeIr
{
    public float Frame { get; set; }
    public float TimeSeconds { get; set; }
    public float Value { get; set; }
}
