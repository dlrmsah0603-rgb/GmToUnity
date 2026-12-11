namespace GmToUnity.Core.Validation;

/// <summary>
/// Minimal, self-contained UnityEngine 2D and SceneManagement C# stubs for offline Roslyn semantic verification.
/// </summary>
public static class UnityEngineStubSource
{
    public const string Source = """
#nullable enable
using System;

namespace UnityEngine
{
    public enum FindObjectsSortMode
    {
        None = 0,
        InstanceID = 1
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

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;
        public const float Infinity = float.PositiveInfinity;

        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int value) => Math.Abs(value);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);
        public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + ((b - a) * Clamp01(t));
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
    }

    public class Object
    {
        public string name { get; set; } = string.Empty;

        public static void DontDestroyOnLoad(Object target) { }
        public static void Destroy(Object obj, float t = 0f) { }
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
        public T? GetComponent<T>() where T : class => default;
        public bool TryGetComponent<T>(out T? component) where T : class { component = default; return false; }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
    }

    public class MonoBehaviour : Behaviour { }

    public sealed class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string name) { this.name = name; }
        public Transform transform { get; } = null!;
        public bool activeSelf => true;
        public string tag { get; set; } = "Untagged";
        public int layer { get; set; }
        public void SetActive(bool value) { }
        public bool CompareTag(string tag) => this.tag == tag;
        public T AddComponent<T>() where T : Component => throw new NotImplementedException();
        public T? GetComponent<T>() where T : class => default;
        public bool TryGetComponent<T>(out T? component) where T : class { component = default; return false; }
    }

    public sealed class Transform : Component
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; } = Vector3.one;
        public Vector3 eulerAngles { get; set; }
        public Vector3 localEulerAngles { get; set; }
        public Quaternion rotation { get; set; } = Quaternion.identity;
        public Transform? parent { get; set; }
        public void Translate(Vector3 translation) { }
        public void Rotate(Vector3 eulers) { }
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

    public class Collider2D : Behaviour
    {
        public Bounds bounds { get; }
        public bool isTrigger { get; set; }
        public Rigidbody2D? attachedRigidbody { get; }
    }

    public sealed class BoxCollider2D : Collider2D
    {
        public Vector2 size { get; set; } = Vector2.one;
        public Vector2 offset { get; set; }
    }

    public sealed class CircleCollider2D : Collider2D
    {
        public float radius { get; set; } = 0.5f;
        public Vector2 offset { get; set; }
    }

    public sealed class Rigidbody2D : Component
    {
        public Vector2 velocity { get; set; }
        public Vector2 linearVelocity { get; set; }
        public float gravityScale { get; set; } = 1f;
        public float mass { get; set; } = 1f;
        public float drag { get; set; }
        public float angularDrag { get; set; } = 0.05f;
        public bool isKinematic { get; set; }
        public void AddForce(Vector2 force) { }
        public void MovePosition(Vector2 position) { }
    }

    public sealed class Collision2D
    {
        public GameObject gameObject { get; } = null!;
        public Collider2D collider { get; } = null!;
        public Transform transform { get; } = null!;
        public Vector2 relativeVelocity { get; }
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
        public static Collider2D[] OverlapBoxAll(Vector2 point, Vector2 size, float angle) => Array.Empty<Collider2D>();
        public static Collider2D? OverlapBox(Vector2 point, Vector2 size, float angle) => null;
        public static Collider2D[] OverlapCircleAll(Vector2 point, float radius) => Array.Empty<Collider2D>();
        public static RaycastHit2D Raycast(Vector2 origin, Vector2 direction, float distance = float.PositiveInfinity) => default;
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
