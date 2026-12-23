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
}
