namespace GmToUnity.Core.Validation;

/// <summary>
/// Minimal, self-contained UnityEngine 2D and SceneManagement C# stubs for offline Roslyn semantic verification.
/// </summary>
public static class UnityEngineStubSource
{
    public const string Source = """
#nullable enable
using System;
using System.Collections;

namespace UnityEngine
{
    public enum FindObjectsSortMode
    {
        None = 0,
        InstanceID = 1
    }

    public enum FilterMode
    {
        Point = 0,
        Bilinear = 1,
        Trilinear = 2
    }

    public enum CameraClearFlags
    {
        Skybox = 1,
        Color = 2,
        SolidColor = 2,
        Depth = 3,
        Nothing = 4
    }

    public enum SpriteAlignment
    {
        Center = 0,
        TopLeft = 1,
        TopCenter = 2,
        TopRight = 3,
        LeftCenter = 4,
        RightCenter = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8,
        Custom = 9
    }

    public enum RigidbodyType2D
    {
        Dynamic = 0,
        Kinematic = 1,
        Static = 2
    }

    public enum ForceMode2D
    {
        Force = 0,
        Impulse = 1
    }

    [Flags]
    public enum RigidbodyConstraints2D
    {
        None = 0,
        FreezePositionX = 1,
        FreezePositionY = 2,
        FreezeRotation = 4,
        FreezePosition = 3,
        FreezeAll = 7
    }

    public enum KeyCode
    {
        None = 0,
        Backspace = 8,
        Tab = 9,
        Return = 13,
        Escape = 27,
        Space = 32,
        Alpha0 = 48, Alpha1 = 49, Alpha2 = 50, Alpha3 = 51, Alpha4 = 52,
        Alpha5 = 53, Alpha6 = 54, Alpha7 = 55, Alpha8 = 56, Alpha9 = 57,
        A = 97, B = 98, C = 99, D = 100, E = 101, F = 102, G = 103, H = 104,
        I = 105, J = 106, K = 107, L = 108, M = 109, N = 110, O = 111, P = 112,
        Q = 113, R = 114, S = 115, T = 116, U = 117, V = 118, W = 119, X = 120,
        Y = 121, Z = 122,
        UpArrow = 273,
        DownArrow = 274,
        RightArrow = 275,
        LeftArrow = 276,
        RightShift = 303,
        LeftShift = 304,
        RightControl = 305,
        LeftControl = 306,
        RightAlt = 307,
        LeftAlt = 308,
        Mouse0 = 323,
        Mouse1 = 324,
        Mouse2 = 325
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeFieldAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HideInInspectorAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class RequireComponentAttribute : Attribute
    {
        public RequireComponentAttribute(Type requiredComponent) { }
        public RequireComponentAttribute(Type requiredComponent, Type requiredComponent2) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RangeAttribute : Attribute
    {
        public RangeAttribute(float min, float max) { }
    }

    public struct Vector2
    {
        public float x;
        public float y;

        public Vector2(float x, float y) { this.x = x; this.y = y; }

        public static Vector2 zero => new(0f, 0f);
        public static Vector2 one => new(1f, 1f);
        public static Vector2 up => new(0f, 1f);
        public static Vector2 down => new(0f, -1f);
        public static Vector2 left => new(-1f, 0f);
        public static Vector2 right => new(1f, 0f);

        public float sqrMagnitude => (x * x) + (y * y);
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector2 normalized
        {
            get
            {
                var mag = magnitude;
                return mag > 1e-5f ? new Vector2(x / mag, y / mag) : zero;
            }
        }

        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static float Dot(Vector2 a, Vector2 b) => (a.x * b.x) + (a.y * b.y);
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => new(a.x + ((b.x - a.x) * t), a.y + ((b.y - a.y) * t));

        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float d) => new(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new(a.x * d, a.y * d);
        public static Vector2 operator /(Vector2 a, float d) => new(a.x / d, a.y / d);

        public static implicit operator Vector3(Vector2 v) => new(v.x, v.y, 0f);
        public static implicit operator Vector2(Vector3 v) => new(v.x, v.y);
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z = 0f) { this.x = x; this.y = y; this.z = z; }

        public static Vector3 zero => new(0f, 0f, 0f);
        public static Vector3 one => new(1f, 1f, 1f);
        public static Vector3 up => new(0f, 1f, 0f);
        public static Vector3 down => new(0f, -1f, 0f);
        public static Vector3 left => new(-1f, 0f, 0f);
        public static Vector3 right => new(1f, 0f, 0f);
        public static Vector3 forward => new(0f, 0f, 1f);
        public static Vector3 back => new(0f, 0f, -1f);

        public float sqrMagnitude => (x * x) + (y * y) + (z * z);
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized
        {
            get
            {
                var mag = magnitude;
                return mag > 1e-5f ? new Vector3(x / mag, y / mag, z / mag) : zero;
            }
        }

        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) =>
            new(a.x + ((b.x - a.x) * t), a.y + ((b.y - a.y) * t), a.z + ((b.z - a.z) * t));

        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new(a.x / d, a.y / d, a.z / d);
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public static Quaternion identity => new() { w = 1f };
        public static Quaternion Euler(float x, float y, float z) => identity;
        public static Quaternion AngleAxis(float angle, Vector3 axis) => identity;
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new(1f, 1f, 1f, 1f);
        public static Color black => new(0f, 0f, 0f, 1f);
        public static Color red => new(1f, 0f, 0f, 1f);
        public static Color green => new(0f, 1f, 0f, 1f);
        public static Color blue => new(0f, 0f, 1f, 1f);
        public static Color clear => new(0f, 0f, 0f, 0f);
    }

    public struct Bounds
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
        public Vector3 extents => size * 0.5f;
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;
    }

    public struct Rect
    {
        public float x { get; set; }
        public float y { get; set; }
        public float width { get; set; }
        public float height { get; set; }
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
    }

    public struct LayerMask
    {
        public int value { get; set; }
        public static int NameToLayer(string layerName) => 0;
        public static int GetMask(params string[] layerNames) => 0;
    }

    public struct Vector2Int
    {
        public int x;
        public int y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public static Vector2Int zero => new(0, 0);
        public static Vector2Int one => new(1, 1);
    }

    public struct Vector3Int
    {
        public int x;
        public int y;
        public int z;
        public Vector3Int(int x, int y, int z = 0) { this.x = x; this.y = y; this.z = z; }
        public static Vector3Int zero => new(0, 0, 0);
        public static Vector3Int one => new(1, 1, 1);
    }

    public struct BoundsInt
    {
        public Vector3Int position { get; set; }
        public Vector3Int size { get; set; }
        public int xMin => position.x;
        public int xMax => position.x + size.x;
        public int yMin => position.y;
        public int yMax => position.y + size.y;
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color(Color32 c) => new(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public struct AnimatorStateInfo
    {
        public float normalizedTime { get; }
        public float length { get; }
        public bool loop { get; }
        public bool IsName(string name) => false;
    }

    public struct ContactFilter2D
    {
        public bool useTriggers { get; set; }
        public bool useLayerMask { get; set; }
        public LayerMask layerMask { get; set; }
    }

    public struct ContactPoint2D
    {
        public Vector2 point { get; }
        public Vector2 normal { get; }
        public Collider2D? collider { get; }
    }

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;
        public const float Infinity = float.PositiveInfinity;
        public const float NegativeInfinity = float.NegativeInfinity;
        public const float Epsilon = 1.401298E-45f;

        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int value) => Math.Abs(value);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);
        public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + ((b - a) * Clamp01(t));
        public static float LerpUnclamped(float a, float b, float t) => a + ((b - a) * t);
        public static float InverseLerp(float a, float b, float value) => a != b ? Clamp01((value - a) / (b - a)) : 0f;
        public static float MoveTowards(float current, float target, float maxDelta) =>
            Math.Abs(target - current) <= maxDelta ? target : current + (Sign(target - current) * maxDelta);
        public static float DeltaAngle(float current, float target) => Repeat(target - current + 180f, 360f) - 180f;
        public static float MoveTowardsAngle(float current, float target, float maxDelta) =>
            MoveTowards(current, current + DeltaAngle(current, target), maxDelta);
        public static float Repeat(float t, float length) => Clamp(t - (Floor(t / length) * length), 0f, length);
        public static float PingPong(float t, float length) => length - Math.Abs(Repeat(t, length * 2f) - length);
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Ceil(float f) => (float)Math.Ceiling(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-5f;
    }

    public static class Time
    {
        public static float deltaTime => 1f / 60f;
        public static float fixedDeltaTime => 1f / 50f;
        public static float unscaledDeltaTime => 1f / 60f;
        public static float time => 0f;
        public static float timeScale { get; set; } = 1f;
    }

    public static class Input
    {
        public static Vector3 mousePosition => Vector3.zero;
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
        public static bool GetKeyUp(KeyCode key) => false;
        public static bool GetMouseButton(int button) => false;
        public static bool GetMouseButtonDown(int button) => false;
        public static bool GetMouseButtonUp(int button) => false;
        public static float GetAxis(string axisName) => 0f;
        public static float GetAxisRaw(string axisName) => 0f;
    }

    public static class Random
    {
        public static float value => 0.5f;
        public static float Range(float minInclusive, float maxInclusive) => minInclusive;
        public static int Range(int minInclusive, int maxExclusive) => minInclusive;
    }

    public static class Debug
    {
        public static void Log(object? message) { }
        public static void LogWarning(object? message) { }
        public static void LogError(object? message) { }
        public static void LogException(Exception exception) { }
        public static void DrawLine(Vector3 start, Vector3 end, Color color, float duration = 0f) { }
        public static void DrawRay(Vector3 start, Vector3 dir, Color color, float duration = 0f) { }
    }

    public class YieldInstruction { }
    public sealed class WaitForSeconds : YieldInstruction { public WaitForSeconds(float seconds) { } }
    public sealed class WaitForFixedUpdate : YieldInstruction { }
    public sealed class WaitForEndOfFrame : YieldInstruction { }
    public sealed class Coroutine : YieldInstruction { }

    public class Object
    {
        public string name { get; set; } = string.Empty;

        public static void DontDestroyOnLoad(Object target) { }
        public static void Destroy(Object obj, float t = 0f) { }
        public static void DestroyImmediate(Object obj) { }
        public static T Instantiate<T>(T original) where T : Object => original;
        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : Object => original;
        public static T? FindObjectOfType<T>() where T : Object => default;
        public static T[] FindObjectsOfType<T>() where T : Object => Array.Empty<T>();
        public static T? FindFirstObjectByType<T>() where T : Object => default;
        public static T[] FindObjectsByType<T>(FindObjectsSortMode sortMode) where T : Object => Array.Empty<T>();
    }

    public class Component : Object
    {
        public GameObject gameObject { get; } = null!;
        public Transform transform { get; } = null!;
        public string tag { get; set; } = "Untagged";
        public bool CompareTag(string tag) => this.tag == tag;
        public T? GetComponent<T>() where T : class => default;
        public bool TryGetComponent<T>(out T? component) where T : class { component = default; return false; }
        public T[] GetComponents<T>() where T : class => Array.Empty<T>();
        public T? GetComponentInChildren<T>() where T : class => default;
        public T[] GetComponentsInChildren<T>() where T : class => Array.Empty<T>();
        public T? GetComponentInParent<T>() where T : class => default;
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => new();
        public Coroutine StartCoroutine(string methodName) => new();
        public void StopCoroutine(Coroutine routine) { }
        public void StopCoroutine(IEnumerator routine) { }
        public void StopCoroutine(string methodName) { }
        public void StopAllCoroutines() { }
        public void Invoke(string methodName, float time) { }
        public void InvokeRepeating(string methodName, float time, float repeatRate) { }
        public void CancelInvoke() { }
        public void CancelInvoke(string methodName) { }
        public bool IsInvoking() => false;
        public bool IsInvoking(string methodName) => false;
    }

    public sealed class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string name) { this.name = name; }
        public Transform transform { get; } = null!;
        public bool activeSelf => true;
        public bool activeInHierarchy => true;
        public string tag { get; set; } = "Untagged";
        public int layer { get; set; }
        public void SetActive(bool value) { }
        public bool CompareTag(string tag) => this.tag == tag;
        public T AddComponent<T>() where T : Component => throw new NotImplementedException();
        public Component AddComponent(Type componentType) => throw new NotImplementedException();
        public T? GetComponent<T>() where T : class => default;
        public bool TryGetComponent<T>(out T? component) where T : class { component = default; return false; }
        public T[] GetComponents<T>() where T : class => Array.Empty<T>();
        public T? GetComponentInChildren<T>() where T : class => default;
        public static GameObject? Find(string name) => null;
        public static GameObject? FindWithTag(string tag) => null;
        public static GameObject[] FindGameObjectsWithTag(string tag) => Array.Empty<GameObject>();
    }

    public sealed class Transform : Component
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; } = Vector3.one;
        public Vector3 eulerAngles { get; set; }
        public Vector3 localEulerAngles { get; set; }
        public Quaternion rotation { get; set; } = Quaternion.identity;
        public Vector3 right => Vector3.right;
        public Vector3 up => Vector3.up;
        public Vector3 forward => Vector3.forward;
        public Transform? parent { get; set; }
        public int childCount => 0;
        public void SetParent(Transform? parent, bool worldPositionStays = true) { this.parent = parent; }
        public Transform GetChild(int index) => this;
        public Transform? Find(string n) => null;
        public void Translate(Vector3 translation) { }
        public void Rotate(Vector3 eulers) { }
    }

    public class Texture : Object { public int width { get; set; } public int height { get; set; } }
    public sealed class Texture2D : Texture { }
    public sealed class Material : Object { public Color color { get; set; } = Color.white; }
    public sealed class Shader : Object { public static Shader? Find(string name) => null; }
    public sealed class Font : Object { }
    public class Renderer : Component { public bool enabled { get; set; } = true; public string sortingLayerName { get; set; } = "Default"; public int sortingOrder { get; set; } }

    public sealed class Camera : Behaviour
    {
        public static Camera? main => null;
        public bool orthographic { get; set; } = true;
        public float orthographicSize { get; set; } = 5f;
        public float aspect { get; set; } = 16f / 9f;
        public Color backgroundColor { get; set; } = Color.black;
        public CameraClearFlags clearFlags { get; set; } = CameraClearFlags.SolidColor;
        public int pixelWidth => 1280;
        public int pixelHeight => 720;
        public Vector3 ScreenToWorldPoint(Vector3 position) => position;
        public Vector3 WorldToScreenPoint(Vector3 position) => position;
        public Vector3 ViewportToWorldPoint(Vector3 position) => position;
    }

    public static class GUI
    {
        public static Color color { get; set; } = Color.white;
        public static void Label(Rect position, string text) { }
    }

    public sealed class AudioClip : Object { public float length { get; } }

    public sealed class AudioSource : Behaviour
    {
        public AudioClip? clip { get; set; }
        public float volume { get; set; } = 1f;
        public float pitch { get; set; } = 1f;
        public bool loop { get; set; }
        public bool mute { get; set; }
        public bool isPlaying => false;
        public bool playOnAwake { get; set; } = true;
        public void Play() { }
        public void PlayOneShot(AudioClip clip, float volumeScale = 1f) { }
        public void Stop() { }
        public void Pause() { }
        public void UnPause() { }
        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume = 1f) { }
    }

    public sealed class AudioListener : Behaviour { }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject => default!;
    }

    public struct Matrix4x4
    {
        public static Matrix4x4 identity => default;
        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => default;
    }

    public struct Keyframe
    {
        public float time { get; set; }
        public float value { get; set; }
        public float inTangent { get; set; }
        public float outTangent { get; set; }
        public Keyframe(float time, float value) { this.time = time; this.value = value; inTangent = 0f; outTangent = 0f; }
        public Keyframe(float time, float value, float inTangent, float outTangent) { this.time = time; this.value = value; this.inTangent = inTangent; this.outTangent = outTangent; }
    }

    public sealed class AnimationCurve
    {
        public Keyframe[] keys { get; set; } = Array.Empty<Keyframe>();
        public int length => keys.Length;
        public AnimationCurve() { }
        public AnimationCurve(params Keyframe[] keys) { this.keys = keys ?? Array.Empty<Keyframe>(); }
        public int AddKey(float time, float value) => AddKey(new Keyframe(time, value));
        public int AddKey(Keyframe key)
        {
            var next = new Keyframe[keys.Length + 1];
            Array.Copy(keys, next, keys.Length);
            next[keys.Length] = key;
            keys = next;
            return keys.Length - 1;
        }
        public float Evaluate(float time)
        {
            if (keys.Length == 0) return 0f;
            if (keys.Length == 1 || time <= keys[0].time) return keys[0].value;
            if (time >= keys[keys.Length - 1].time) return keys[keys.Length - 1].value;
            for (var i = 0; i < keys.Length - 1; i++)
            {
                if (time >= keys[i].time && time <= keys[i + 1].time)
                {
                    var span = keys[i + 1].time - keys[i].time;
                    var t = span > 0f ? (time - keys[i].time) / span : 0f;
                    return Mathf.Lerp(keys[i].value, keys[i + 1].value, t);
                }
            }
            return keys[keys.Length - 1].value;
        }
    }

    public sealed class AnimationClip : Object
    {
        public float length { get; }
        public float frameRate { get; set; }
        public void SetCurve(string relativePath, Type type, string propertyName, AnimationCurve curve) { }
    }
    public class RuntimeAnimatorController : Object { }

    public sealed class Animator : Behaviour
    {
        public RuntimeAnimatorController? runtimeAnimatorController { get; set; }
        public float speed { get; set; } = 1f;
        public void Play(string stateName) { }
        public void Play(string stateName, int layer, float normalizedTime = float.NegativeInfinity) { }
        public void SetBool(string name, bool value) { }
        public void SetFloat(string name, float value) { }
        public void SetInteger(string name, int value) { }
        public void SetTrigger(string name) { }
        public void ResetTrigger(string name) { }
        public bool GetBool(string name) => false;
        public float GetFloat(string name) => 0f;
        public int GetInteger(string name) => 0;
        public AnimatorStateInfo GetCurrentAnimatorStateInfo(int layerIndex) => default;
    }

    public sealed class Sprite : Object { }

    public sealed class SpriteRenderer : Behaviour
    {
        public Sprite? sprite { get; set; }
        public Color color { get; set; } = Color.white;
        public bool flipX { get; set; }
        public bool flipY { get; set; }
        public string sortingLayerName { get; set; } = "Default";
        public int sortingOrder { get; set; }
    }

    public sealed class PhysicsMaterial2D : Object
    {
        public float bounciness { get; set; }
        public float friction { get; set; }
    }

    public class Collider2D : Behaviour
    {
        public Bounds bounds { get; }
        public Vector2 offset { get; set; }
        public bool isTrigger { get; set; }
        public bool usedByEffector { get; set; }
        public PhysicsMaterial2D? sharedMaterial { get; set; }
        public Rigidbody2D? attachedRigidbody { get; }
        public bool OverlapPoint(Vector2 point) => false;
    }

    public sealed class BoxCollider2D : Collider2D
    {
        public Vector2 size { get; set; } = Vector2.one;
    }

    public sealed class CircleCollider2D : Collider2D
    {
        public float radius { get; set; } = 0.5f;
    }

    public sealed class CapsuleCollider2D : Collider2D
    {
        public Vector2 size { get; set; } = Vector2.one;
    }

    public sealed class PolygonCollider2D : Collider2D
    {
        public Vector2[] points { get; set; } = Array.Empty<Vector2>();
    }

    public sealed class EdgeCollider2D : Collider2D
    {
        public Vector2[] points { get; set; } = Array.Empty<Vector2>();
    }

    public sealed class CompositeCollider2D : Collider2D { }

    public sealed class Rigidbody2D : Component
    {
        public RigidbodyType2D bodyType { get; set; } = RigidbodyType2D.Dynamic;
        public Vector2 velocity { get; set; }
        public Vector2 linearVelocity { get; set; }
        public float angularVelocity { get; set; }
        public float rotation { get; set; }
        public Vector2 position { get; set; }
        public float gravityScale { get; set; } = 1f;
        public float mass { get; set; } = 1f;
        public float drag { get; set; }
        public float angularDrag { get; set; } = 0.05f;
        public float linearDamping { get; set; }
        public float angularDamping { get; set; } = 0.05f;
        public bool isKinematic { get; set; }
        public bool simulated { get; set; } = true;
        public RigidbodyConstraints2D constraints { get; set; }
        public void AddForce(Vector2 force) { }
        public void AddForce(Vector2 force, ForceMode2D mode) { }
        public void AddTorque(float torque) { }
        public void MovePosition(Vector2 position) { }
        public void MoveRotation(float angle) { }
    }

    public sealed class Collision2D
    {
        public GameObject gameObject { get; } = null!;
        public Collider2D collider { get; } = null!;
        public Transform transform { get; } = null!;
        public Vector2 relativeVelocity { get; }
        public int contactCount => 0;
        public ContactPoint2D[] contacts => Array.Empty<ContactPoint2D>();
        public ContactPoint2D GetContact(int index) => default;
    }

    public struct RaycastHit2D
    {
        public Collider2D? collider { get; set; }
        public Vector2 point { get; set; }
        public Vector2 normal { get; set; }
        public float distance { get; set; }
    }

    public static class Physics2D
    {
        public const int DefaultRaycastLayers = -5;
        public static Collider2D[] OverlapBoxAll(Vector2 point, Vector2 size, float angle) => Array.Empty<Collider2D>();
        public static Collider2D[] OverlapBoxAll(Vector2 point, Vector2 size, float angle, int layerMask) => Array.Empty<Collider2D>();
        public static Collider2D? OverlapBox(Vector2 point, Vector2 size, float angle) => null;
        public static Collider2D? OverlapBox(Vector2 point, Vector2 size, float angle, int layerMask) => null;
        public static Collider2D[] OverlapCircleAll(Vector2 point, float radius) => Array.Empty<Collider2D>();
        public static Collider2D[] OverlapCircleAll(Vector2 point, float radius, int layerMask) => Array.Empty<Collider2D>();
        public static Collider2D? OverlapCircle(Vector2 point, float radius) => null;
        public static Collider2D? OverlapCircle(Vector2 point, float radius, int layerMask) => null;
        public static Collider2D? OverlapPoint(Vector2 point) => null;
        public static Collider2D? OverlapPoint(Vector2 point, int layerMask) => null;
        public static RaycastHit2D Raycast(Vector2 origin, Vector2 direction, float distance = float.PositiveInfinity) => default;
        public static RaycastHit2D Raycast(Vector2 origin, Vector2 direction, float distance, int layerMask) => default;
        public static RaycastHit2D[] RaycastAll(Vector2 origin, Vector2 direction, float distance = float.PositiveInfinity) => Array.Empty<RaycastHit2D>();
        public static RaycastHit2D[] RaycastAll(Vector2 origin, Vector2 direction, float distance, int layerMask) => Array.Empty<RaycastHit2D>();
        public static RaycastHit2D Linecast(Vector2 start, Vector2 end, int layerMask = DefaultRaycastLayers) => default;
    }

    public class GridLayout : Behaviour
    {
        public Vector3 cellSize { get; set; } = Vector3.one;
        public Vector3Int WorldToCell(Vector3 worldPosition) => Vector3Int.zero;
        public Vector3 CellToWorld(Vector3Int cellPosition) => Vector3.zero;
        public Vector3 GetCellCenterWorld(Vector3Int position) => Vector3.zero;
    }

    public sealed class Grid : GridLayout { }

    public static class JsonUtility
    {
        public static T? FromJson<T>(string json) => default;
        public static string ToJson(object obj, bool prettyPrint = false) => "{}";
    }

    public static class Application
    {
        public static string dataPath => string.Empty;
        public static string persistentDataPath => string.Empty;
        public static int targetFrameRate { get; set; } = 60;
        public static bool isPlaying => false;
        public static void Quit() { }
    }

    public static class PlayerPrefs
    {
        public static int GetInt(string key, int defaultValue = 0) => defaultValue;
        public static void SetInt(string key, int value) { }
        public static float GetFloat(string key, float defaultValue = 0f) => defaultValue;
        public static void SetFloat(string key, float value) { }
        public static string GetString(string key, string defaultValue = "") => defaultValue;
        public static void SetString(string key, string value) { }
        public static bool HasKey(string key) => false;
        public static void Save() { }
    }

    public enum FullScreenMode
    {
        ExclusiveFullScreen = 0,
        FullScreenWindow = 1,
        MaximizedWindow = 2,
        Windowed = 3
    }

    public struct Resolution
    {
        public int width { get; set; }
        public int height { get; set; }
        public int refreshRate { get; set; }
    }

    public static class Screen
    {
        public static int width => 1920;
        public static int height => 1080;
        public static bool fullScreen { get; set; }
        public static FullScreenMode fullScreenMode { get; set; } = FullScreenMode.FullScreenWindow;
        public static Resolution currentResolution => new() { width = 1920, height = 1080, refreshRate = 60 };
        public static Resolution[] resolutions => Array.Empty<Resolution>();
        public static void SetResolution(int width, int height, bool fullscreen) { }
        public static void SetResolution(int width, int height, bool fullscreen, int preferredRefreshRate) { }
        public static void SetResolution(int width, int height, FullScreenMode fullscreenMode) { }
        public static void SetResolution(int width, int height, FullScreenMode fullscreenMode, int preferredRefreshRate) { }
    }
}

namespace UnityEngine.Tilemaps
{
    [Flags]
    public enum TileFlags
    {
        None = 0,
        LockColor = 1,
        LockTransform = 2,
        InstantiateGameObjectRuntimeOnly = 4,
        LockAll = 3
    }

    public class TileBase : ScriptableObject { }

    public class Tile : TileBase
    {
        public Sprite? sprite { get; set; }
        public Color color { get; set; } = Color.white;
    }

    public sealed class Tilemap : Behaviour
    {
        public Color color { get; set; } = Color.white;
        public Vector3Int size { get; }
        public BoundsInt cellBounds { get; }
        public TileBase? GetTile(Vector3Int position) => null;
        public T? GetTile<T>(Vector3Int position) where T : TileBase => null;
        public void SetTile(Vector3Int position, TileBase? tile) { }
        public void SetTileFlags(Vector3Int position, TileFlags flags) { }
        public void SetTransformMatrix(Vector3Int position, Matrix4x4 matrix) { }
        public bool HasTile(Vector3Int position) => false;
        public void ClearAllTiles() { }
        public Vector3Int WorldToCell(Vector3 worldPosition) => Vector3Int.zero;
        public Vector3 CellToWorld(Vector3Int cellPosition) => Vector3.zero;
        public Vector3 GetCellCenterWorld(Vector3Int position) => Vector3.zero;
    }

    public sealed class TilemapRenderer : Behaviour
    {
        public int sortingOrder { get; set; }
        public string sortingLayerName { get; set; } = "Default";
    }

    public sealed class TilemapCollider2D : Collider2D { }
}

namespace UnityEngine.UI
{
    public class Text : Behaviour
    {
        public string text { get; set; } = string.Empty;
        public Color color { get; set; } = Color.white;
        public int fontSize { get; set; } = 14;
    }

    public class Image : Behaviour
    {
        public Sprite? sprite { get; set; }
        public Color color { get; set; } = Color.white;
        public float fillAmount { get; set; } = 1f;
    }

    public sealed class Canvas : Behaviour
    {
        public int sortingOrder { get; set; }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public int buildIndex { get; set; }
        public string name { get; set; }
    }

    public static class SceneManager
    {
        public static Scene GetActiveScene() => default;
        public static void LoadScene(string sceneName) { }
        public static void LoadScene(int sceneBuildIndex) { }
    }
}
""";
}
