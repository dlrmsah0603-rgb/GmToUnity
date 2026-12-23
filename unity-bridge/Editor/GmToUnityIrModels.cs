using System;
using System.Collections.Generic;
using UnityEngine;

namespace GmToUnity.EditorBridge
{
    [Serializable]
    public sealed class GmProjectIrDto
    {
        public string schemaVersion = "1.0";
        public string projectName = string.Empty;
        public string gmsResourceVersion = string.Empty;
        public GmConversionOptionsDto options = new GmConversionOptionsDto();
        public List<GmSpriteIrDto> sprites = new List<GmSpriteIrDto>();
        public List<GmObjectIrDto> objects = new List<GmObjectIrDto>();
        public List<GmRoomIrDto> rooms = new List<GmRoomIrDto>();
        public List<GmScriptIrDto> scripts = new List<GmScriptIrDto>();
        public List<GmSoundIrDto> sounds = new List<GmSoundIrDto>();
        public List<GmTilesetIrDto> tilesets = new List<GmTilesetIrDto>();
        public List<GmFontIrDto> fonts = new List<GmFontIrDto>();
        public List<GmPathIrDto> paths = new List<GmPathIrDto>();
        public List<GmShaderIrDto> shaders = new List<GmShaderIrDto>();
        public List<GmAnimCurveIrDto> animCurves = new List<GmAnimCurveIrDto>();
        public List<GmSequenceIrDto> sequences = new List<GmSequenceIrDto>();
    }

    [Serializable]
    public sealed class GmConversionOptionsDto
    {
        public float pixelsPerUnit = 32f;
        public bool useGmBehaviourBase = true;
        public string targetUnityVersion = "2022.3-6000";
    }

    [Serializable]
    public sealed class GmColorRgbaDto
    {
        public float r = 1f;
        public float g = 1f;
        public float b = 1f;
        public float a = 1f;
        public string hex = "#FFFFFFFF";

        public Color ToUnityColor() => new Color(r, g, b, a);
    }

    [Serializable]
    public sealed class GmSpriteIrDto
    {
        public string name = string.Empty;
        public int width;
        public int height;
        public float unityWidth;
        public float unityHeight;
        public float pixelsPerUnit = 32f;
        public float originX;
        public float originY;
        public float pivotX = 0.5f;
        public float pivotY = 0.5f;
        public float playbackSpeed = 30f;
        public int playbackSpeedType;
        public int bboxMode;
        public int bboxLeft;
        public int bboxRight;
        public int bboxTop;
        public int bboxBottom;
        public float colliderOffsetX;
        public float colliderOffsetY;
        public float colliderSizeX;
        public float colliderSizeY;
        public int collisionKind;
        public List<GmSpriteFrameIrDto> frames = new List<GmSpriteFrameIrDto>();
    }

    [Serializable]
    public sealed class GmSpriteFrameIrDto
    {
        public string frameId = string.Empty;
        public string relativeImagePath = string.Empty;
        public bool existsOnDisk;
    }

    [Serializable]
    public sealed class GmObjectIrDto
    {
        public string name = string.Empty;
        public string unityClassName = string.Empty;
        public string spriteName = string.Empty;
        public string spriteMaskName = string.Empty;
        public string parentObjectName = string.Empty;
        public bool solid;
        public bool visible = true;
        public bool persistent;
        public bool managed = true;
        public GmObjectPhysicsIrDto physics = new GmObjectPhysicsIrDto();
    }

    [Serializable]
    public sealed class GmObjectPhysicsIrDto
    {
        public bool enabled;
        public bool sensor;
        public int shape;
        public float density = 0.5f;
        public float restitution = 0.1f;
        public float linearDamping = 0.1f;
        public float angularDamping = 0.1f;
        public float friction = 0.2f;
        public bool startAwake = true;
        public bool kinematic;
    }

    [Serializable]
    public sealed class GmRoomIrDto
    {
        public string name = string.Empty;
        public int orderIndex;
        public int width = 1366;
        public int height = 768;
        public float unityWidth;
        public float unityHeight;
        public bool persistent;
        public string unityBootstrapperClassName = string.Empty;
        public List<GmRoomLayerIrDto> layers = new List<GmRoomLayerIrDto>();
    }

    [Serializable]
    public sealed class GmRoomLayerIrDto
    {
        public string name = string.Empty;
        public string layerType = string.Empty;
        public int depth;
        public int sortingOrder;
        public bool visible = true;
        public GmColorRgbaDto color = new GmColorRgbaDto();
        public string backgroundSpriteName = string.Empty;
        public GmRoomBackgroundLayerIrDto background;
        public GmRoomTileLayerIrDto tileMap;
        public List<GmRoomAssetIrDto> assets = new List<GmRoomAssetIrDto>();
        public List<GmRoomInstanceIrDto> instances = new List<GmRoomInstanceIrDto>();
    }

    [Serializable]
    public sealed class GmRoomBackgroundLayerIrDto
    {
        public string spriteName = string.Empty;
        public GmColorRgbaDto color = new GmColorRgbaDto();
        public bool hTiled;
        public bool vTiled;
        public bool stretch;
        public float hSpeed;
        public float vSpeed;
        public float offsetX;
        public float offsetY;
        public float animationFps = 15f;
        public int animationSpeedType;
    }

    [Serializable]
    public sealed class GmRoomTileLayerIrDto
    {
        public string tilesetName = string.Empty;
        public float offsetX;
        public float offsetY;
        public float unityOffsetX;
        public float unityOffsetY;
        public int gridWidth;
        public int gridHeight;
        public int tileDataFormat;
        public List<long> tileData = new List<long>();
        public List<long> tileCompressedData = new List<long>();
    }

    [Serializable]
    public sealed class GmRoomAssetIrDto
    {
        public string name = string.Empty;
        public string assetType = string.Empty;
        public string spriteName = string.Empty;
        public float gmsX;
        public float gmsY;
        public float unityX;
        public float unityY;
        public float scaleX = 1f;
        public float scaleY = 1f;
        public float rotation;
        public GmColorRgbaDto color = new GmColorRgbaDto();
        public float headPosition;
        public float animationSpeed = 1f;
    }

    [Serializable]
    public sealed class GmRoomInstanceIrDto
    {
        public string instanceName = string.Empty;
        public string objectName = string.Empty;
        public float gmsX;
        public float gmsY;
        public float unityX;
        public float unityY;
        public float scaleX = 1f;
        public float scaleY = 1f;
        public float rotation;
        public GmColorRgbaDto color = new GmColorRgbaDto();
        public bool hasCreationCode;
    }

    [Serializable]
    public sealed class GmScriptIrDto
    {
        public string name = string.Empty;
        public string unityClassName = string.Empty;
    }

    [Serializable]
    public sealed class GmSoundIrDto
    {
        public string name = string.Empty;
        public string soundFileName = string.Empty;
        public string relativeAudioPath = string.Empty;
        public bool existsOnDisk;
        public float volume = 1f;
        public bool preload = true;
        public int audioType;
        public int sampleRate = 44100;
        public int bitRate = 128;
        public int bitDepth = 1;
        public int compression;
        public float duration;
        public string audioGroupName = string.Empty;
    }

    [Serializable]
    public sealed class GmTilesetIrDto
    {
        public string name = string.Empty;
        public string spriteName = string.Empty;
        public int tileWidth = 16;
        public int tileHeight = 16;
        public float unityTileWidth;
        public float unityTileHeight;
        public int tileOffsetX;
        public int tileOffsetY;
        public int tileHSep;
        public int tileVSep;
        public int tileCount;
        public int outColumns;
    }

    [Serializable]
    public sealed class GmFontIrDto
    {
        public string name = string.Empty;
        public string fontFamily = string.Empty;
        public float size = 12f;
        public bool bold;
        public bool italic;
        public int antiAlias = 1;
        public bool usesSdf;
        public bool includeTtf;
        public string relativeTtfPath = string.Empty;
        public bool existsOnDisk;
    }

    [Serializable]
    public sealed class GmPathIrDto
    {
        public string name = string.Empty;
        public int kind;
        public bool closed;
        public int precision = 4;
        public List<GmPathPointIrDto> points = new List<GmPathPointIrDto>();
    }

    [Serializable]
    public sealed class GmPathPointIrDto
    {
        public float gmsX;
        public float gmsY;
        public float unityX;
        public float unityY;
        public float speed = 100f;
    }

    [Serializable]
    public sealed class GmShaderIrDto
    {
        public string name = string.Empty;
        public int shaderType = 1;
        public string relativeVertexPath = string.Empty;
        public string relativeFragmentPath = string.Empty;
        public string unityShaderName = string.Empty;
    }

    [Serializable]
    public sealed class GmAnimCurveIrDto
    {
        public string name = string.Empty;
        public int functionType;
        public List<GmAnimCurveChannelIrDto> channels = new List<GmAnimCurveChannelIrDto>();
    }

    [Serializable]
    public sealed class GmAnimCurveChannelIrDto
    {
        public string name = string.Empty;
        public bool visible = true;
        public GmColorRgbaDto color = new GmColorRgbaDto();
        public List<GmAnimCurvePointIrDto> points = new List<GmAnimCurvePointIrDto>();
    }

    [Serializable]
    public sealed class GmAnimCurvePointIrDto
    {
        public float x;
        public float y;
        public float th0;
        public float th1;
        public float tv0;
        public float tv1;
    }

    [Serializable]
    public sealed class GmSequenceIrDto
    {
        public string name = string.Empty;
        public float lengthFrames = 60f;
        public int playbackMode;
        public float playbackSpeed = 30f;
        public int playbackSpeedType;
        public float xOrigin;
        public float yOrigin;
        public List<GmSequenceTrackIrDto> tracks = new List<GmSequenceTrackIrDto>();
    }

    [Serializable]
    public sealed class GmSequenceTrackIrDto
    {
        public string name = string.Empty;
        public string trackPath = string.Empty;
        public string trackType = string.Empty;
        public string targetAssetName = string.Empty;
        public List<GmSequenceVec2KeyframeIrDto> positionKeyframes = new List<GmSequenceVec2KeyframeIrDto>();
        public List<GmSequenceVec2KeyframeIrDto> scaleKeyframes = new List<GmSequenceVec2KeyframeIrDto>();
        public List<GmSequenceScalarKeyframeIrDto> rotationKeyframes = new List<GmSequenceScalarKeyframeIrDto>();
        public List<GmSequenceScalarKeyframeIrDto> alphaKeyframes = new List<GmSequenceScalarKeyframeIrDto>();
    }

    [Serializable]
    public sealed class GmSequenceVec2KeyframeIrDto
    {
        public float frame;
        public float timeSeconds;
        public float gmsX;
        public float gmsY;
        public float unityX;
        public float unityY;
    }

    [Serializable]
    public sealed class GmSequenceScalarKeyframeIrDto
    {
        public float frame;
        public float timeSeconds;
        public float value;
    }
}
