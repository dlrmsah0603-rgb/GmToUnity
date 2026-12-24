#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace GmToUnity.Runtime
{
    /// <summary>
    /// Static GML-compatible runtime helper functions and global state for transpiled Unity C# scripts.
    /// Compatible with Unity 2022.3 LTS and Unity 6+.
    /// </summary>
    public static class GmRuntime
    {
        public const KeyCode VkLeft = KeyCode.LeftArrow;
        public const KeyCode VkRight = KeyCode.RightArrow;
        public const KeyCode VkUp = KeyCode.UpArrow;
        public const KeyCode VkDown = KeyCode.DownArrow;
        public const KeyCode VkSpace = KeyCode.Space;
        public const KeyCode VkEnter = KeyCode.Return;
        public const KeyCode VkEscape = KeyCode.Escape;
        public const KeyCode VkShift = KeyCode.LeftShift;
        public const KeyCode VkControl = KeyCode.LeftControl;
        public const KeyCode VkAlt = KeyCode.LeftAlt;

        public static Dictionary<string, object?> Globals { get; } = new(StringComparer.Ordinal);

        public static void SetGlobal(string key, object? value)
        {
            Globals[key] = value;
        }

        public static T GetGlobal<T>(string key, T defaultValue = default!)
        {
            if (Globals.TryGetValue(key, out var raw) && raw is T typed)
            {
                return typed;
            }

            return defaultValue;
        }

        public static bool KeyboardCheck(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var kb = Keyboard.current;
            if (kb == null) return false;
            var mapped = MapKeyCode(key);
            return mapped != Key.None && kb[mapped].isPressed;
#else
            return Input.GetKey(key);
#endif
        }

        public static bool KeyboardCheckPressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var kb = Keyboard.current;
            if (kb == null) return false;
            var mapped = MapKeyCode(key);
            return mapped != Key.None && kb[mapped].wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }

        public static bool KeyboardCheckReleased(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var kb = Keyboard.current;
            if (kb == null) return false;
            var mapped = MapKeyCode(key);
            return mapped != Key.None && kb[mapped].wasReleasedThisFrame;
#else
            return Input.GetKeyUp(key);
#endif
        }

        public static bool MouseCheckButton(int button)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var mouse = Mouse.current;
            if (mouse == null) return false;
            return button switch
            {
                0 => mouse.leftButton.isPressed,
                1 => mouse.rightButton.isPressed,
                2 => mouse.middleButton.isPressed,
                _ => false
            };
#else
            return Input.GetMouseButton(button);
#endif
        }

        public static bool MouseCheckButtonPressed(int button)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var mouse = Mouse.current;
            if (mouse == null) return false;
            return button switch
            {
                0 => mouse.leftButton.wasPressedThisFrame,
                1 => mouse.rightButton.wasPressedThisFrame,
                2 => mouse.middleButton.wasPressedThisFrame,
                _ => false
            };
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

        public static bool MouseCheckButtonReleased(int button)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var mouse = Mouse.current;
            if (mouse == null) return false;
            return button switch
            {
                0 => mouse.leftButton.wasReleasedThisFrame,
                1 => mouse.rightButton.wasReleasedThisFrame,
                2 => mouse.middleButton.wasReleasedThisFrame,
                _ => false
            };
#else
            return Input.GetMouseButtonUp(button);
#endif
        }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        private static Key MapKeyCode(KeyCode keyCode) => keyCode switch
        {
            KeyCode.LeftArrow => Key.LeftArrow,
            KeyCode.RightArrow => Key.RightArrow,
            KeyCode.UpArrow => Key.UpArrow,
            KeyCode.DownArrow => Key.DownArrow,
            KeyCode.Space => Key.Space,
            KeyCode.Return => Key.Enter,
            KeyCode.Escape => Key.Escape,
            KeyCode.LeftShift => Key.LeftShift,
            KeyCode.RightShift => Key.RightShift,
            KeyCode.LeftControl => Key.LeftCtrl,
            KeyCode.RightControl => Key.RightCtrl,
            KeyCode.LeftAlt => Key.LeftAlt,
            KeyCode.RightAlt => Key.RightAlt,
            KeyCode.Backspace => Key.Backspace,
            KeyCode.Tab => Key.Tab,
            KeyCode.A => Key.A, KeyCode.B => Key.B, KeyCode.C => Key.C, KeyCode.D => Key.D,
            KeyCode.E => Key.E, KeyCode.F => Key.F, KeyCode.G => Key.G, KeyCode.H => Key.H,
            KeyCode.I => Key.I, KeyCode.J => Key.J, KeyCode.K => Key.K, KeyCode.L => Key.L,
            KeyCode.M => Key.M, KeyCode.N => Key.N, KeyCode.O => Key.O, KeyCode.P => Key.P,
            KeyCode.Q => Key.Q, KeyCode.R => Key.R, KeyCode.S => Key.S, KeyCode.T => Key.T,
            KeyCode.U => Key.U, KeyCode.V => Key.V, KeyCode.W => Key.W, KeyCode.X => Key.X,
            KeyCode.Y => Key.Y, KeyCode.Z => Key.Z,
            KeyCode.Alpha0 => Key.Digit0, KeyCode.Alpha1 => Key.Digit1, KeyCode.Alpha2 => Key.Digit2,
            KeyCode.Alpha3 => Key.Digit3, KeyCode.Alpha4 => Key.Digit4, KeyCode.Alpha5 => Key.Digit5,
            KeyCode.Alpha6 => Key.Digit6, KeyCode.Alpha7 => Key.Digit7, KeyCode.Alpha8 => Key.Digit8,
            KeyCode.Alpha9 => Key.Digit9,
            _ => Key.None
        };
#endif

        public static float Sign(float value)
        {
            if (value > 0f) return 1f;
            if (value < 0f) return -1f;
            return 0f;
        }

        public static float Clamp(float value, float min, float max) => Mathf.Clamp(value, min, max);

        public static float Lerp(float a, float b, float t) => Mathf.Lerp(a, b, t);

        public static float PointDistance(float x1, float y1, float x2, float y2)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            return Mathf.Sqrt((dx * dx) + (dy * dy));
        }

        /// <summary>
        /// Converts an absolute GMS2 Y-Down pixel coordinate into a Unity Y-Up world coordinate
        /// relative to the current orthographic camera height (roomHeight - gmsY / ppu).
        /// </summary>
        public static float GmsYToUnityY(float gmsY, float pixelsPerUnit = 32f)
        {
            var ppu = pixelsPerUnit > 0f ? pixelsPerUnit : 32f;
            var cam = Camera.main;
            var roomHeightUnits = cam != null ? cam.orthographicSize * 2f : 24f;
            return roomHeightUnits - (gmsY / ppu);
        }

        public static float PointDirection(float x1, float y1, float x2, float y2)
        {
            var angle = Mathf.Atan2(y2 - y1, x2 - x1) * Mathf.Rad2Deg;
            return (angle + 360f) % 360f;
        }

        public static float LengthDirX(float len, float dirDeg) =>
            len * Mathf.Cos(dirDeg * Mathf.Deg2Rad);

        public static float LengthDirY(float len, float dirDeg) =>
            len * Mathf.Sin(dirDeg * Mathf.Deg2Rad);

        public static float RandomRange(float min, float max) =>
            UnityEngine.Random.Range(min, max);

        public static int IRandomRange(int minInclusive, int maxInclusive) =>
            UnityEngine.Random.Range(minInclusive, maxInclusive + 1);

        public static T Choose<T>(params T[] items)
        {
            if (items.Length == 0)
            {
                throw new ArgumentException("Choose requires at least one item.", nameof(items));
            }

            return items[UnityEngine.Random.Range(0, items.Length)];
        }

        public static void RoomGoto(string sceneName) => SceneManager.LoadScene(sceneName);

        public static void RoomRestart()
        {
            var active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        public static void RoomGotoNext()
        {
            var active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex + 1);
        }

        public static bool InstanceExists<T>() where T : GmBehaviour
        {
#if UNITY_6000_0_OR_NEWER
            return UnityEngine.Object.FindFirstObjectByType<T>() != null;
#else
            return UnityEngine.Object.FindObjectOfType<T>() != null;
#endif
        }

        public static int InstanceNumber<T>() where T : GmBehaviour
        {
#if UNITY_6000_0_OR_NEWER
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None).Length;
#else
            return UnityEngine.Object.FindObjectsOfType<T>().Length;
#endif
        }

        public static T? InstanceNearest<T>(float targetX, float targetY) where T : GmBehaviour
        {
#if UNITY_6000_0_OR_NEWER
            var candidates = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#else
            var candidates = UnityEngine.Object.FindObjectsOfType<T>();
#endif
            T? nearest = null;
            var bestDistSq = float.PositiveInfinity;
            foreach (var candidate in candidates)
            {
                if (candidate == null)
                {
                    continue;
                }

                var dx = candidate.x - targetX;
                var dy = candidate.y - targetY;
                var distSq = (dx * dx) + (dy * dy);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    nearest = candidate;
                }
            }

            return nearest;
        }

        private sealed class RegisteredSound
        {
            public AudioClip Clip { get; }
            public float DefaultVolume { get; }

            public RegisteredSound(AudioClip clip, float defaultVolume)
            {
                Clip = clip;
                DefaultVolume = Mathf.Clamp01(defaultVolume);
            }
        }

        private static readonly Dictionary<string, RegisteredSound> SoundRegistry = new(StringComparer.OrdinalIgnoreCase);
        private static AudioSource? _sharedAudioSource;

        public static void RegisterSound(string soundName, AudioClip? clip, float defaultVolume = 1f)
        {
            if (string.IsNullOrWhiteSpace(soundName) || clip == null)
            {
                return;
            }

            SoundRegistry[soundName] = new RegisteredSound(clip, defaultVolume);
        }

        public static AudioClip? GetSound(string soundName)
        {
            if (string.IsNullOrWhiteSpace(soundName))
            {
                return null;
            }

            return SoundRegistry.TryGetValue(soundName, out var entry) ? entry.Clip : null;
        }

        public static void ClearSounds()
        {
            SoundRegistry.Clear();
        }

        private static readonly Dictionary<string, GameObject> PrefabRegistry = new(StringComparer.OrdinalIgnoreCase);

        public static void RegisterPrefab(string key, GameObject? prefab)
        {
            if (string.IsNullOrWhiteSpace(key) || prefab == null)
            {
                return;
            }

            PrefabRegistry[key] = prefab;
        }

        public static bool TryGetPrefab<T>(out GameObject? prefab) where T : Component
        {
            return PrefabRegistry.TryGetValue(typeof(T).Name, out prefab) && prefab != null;
        }

        public static GameObject? GetPrefab(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            return PrefabRegistry.TryGetValue(key, out var prefab) ? prefab : null;
        }

        public static void ClearPrefabs()
        {
            PrefabRegistry.Clear();
        }

        public static void AudioPlaySound(AudioSource? source, AudioClip? clip, float volume = 1f)
        {
            if (source != null && clip != null)
            {
                source.PlayOneShot(clip, Mathf.Clamp01(volume));
            }
        }

        public static void AudioPlaySound(string soundName, float volume = 1f, bool loop = false)
        {
            if (string.IsNullOrWhiteSpace(soundName) || !SoundRegistry.TryGetValue(soundName, out var entry) || entry.Clip == null)
            {
                return;
            }

            var source = EnsureSharedAudioSource();
            var effectiveVolume = Mathf.Clamp01(volume * entry.DefaultVolume);
            if (loop)
            {
                source.clip = entry.Clip;
                source.volume = effectiveVolume;
                source.loop = true;
                source.Play();
            }
            else
            {
                source.PlayOneShot(entry.Clip, effectiveVolume);
            }
        }

        public static void AudioStopAll()
        {
            if (_sharedAudioSource != null)
            {
                _sharedAudioSource.Stop();
            }
        }

        private static AudioSource EnsureSharedAudioSource()
        {
            if (_sharedAudioSource != null)
            {
                return _sharedAudioSource;
            }

            var host = new GameObject("GmRuntimeAudio");
            UnityEngine.Object.DontDestroyOnLoad(host);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            _sharedAudioSource = source;
            return source;
        }

        // --- Draw / Immediate-Mode Text (call inside OnGUI) ---

        public static Color DrawColor { get; private set; } = Color.white;

        public static void DrawSetColor(Color color)
        {
            DrawColor = new Color(color.r, color.g, color.b, DrawColor.a);
        }

        public static void DrawSetAlpha(float alpha)
        {
            DrawColor = new Color(DrawColor.r, DrawColor.g, DrawColor.b, Mathf.Clamp01(alpha));
        }

        public static void DrawText(float screenX, float screenY, string? text)
        {
            var previousColor = GUI.color;
            GUI.color = DrawColor;
            GUI.Label(new Rect(screenX, screenY, 1000f, 40f), text ?? string.Empty);
            GUI.color = previousColor;
        }

        public static void DrawText(float screenX, float screenY, object? value) =>
            DrawText(screenX, screenY, value != null ? value.ToString() : string.Empty);

        // --- Data Structures: ds_list ---

        public static List<object?> DsListCreate() => new List<object?>();

        public static List<T> DsListCreate<T>() => new List<T>();

        public static void DsListAdd<T>(List<T>? list, params T[] values)
        {
            if (list == null || values == null)
            {
                return;
            }

            list.AddRange(values);
        }

        public static T DsListFindValue<T>(List<T>? list, int index, T defaultValue = default!)
        {
            if (list == null || index < 0 || index >= list.Count)
            {
                return defaultValue;
            }

            return list[index];
        }

        public static int DsListFindIndex<T>(List<T>? list, T value) =>
            list == null ? -1 : list.IndexOf(value);

        public static int DsListSize<T>(List<T>? list) => list?.Count ?? 0;

        public static void DsListDelete<T>(List<T>? list, int index)
        {
            if (list != null && index >= 0 && index < list.Count)
            {
                list.RemoveAt(index);
            }
        }

        public static void DsListClear<T>(List<T>? list) => list?.Clear();

        public static void DsListDestroy<T>(List<T>? list) => list?.Clear();

        // --- Data Structures: ds_map ---

        public static Dictionary<string, object?> DsMapCreate() =>
            new Dictionary<string, object?>(StringComparer.Ordinal);

        public static Dictionary<TKey, TValue> DsMapCreate<TKey, TValue>() where TKey : notnull =>
            new Dictionary<TKey, TValue>();

        public static void DsMapSet<TKey, TValue>(Dictionary<TKey, TValue>? map, TKey key, TValue value) where TKey : notnull
        {
            if (map != null)
            {
                map[key] = value;
            }
        }

        public static TValue DsMapFindValue<TKey, TValue>(Dictionary<TKey, TValue>? map, TKey key, TValue defaultValue = default!) where TKey : notnull
        {
            if (map != null && map.TryGetValue(key, out var found))
            {
                return found;
            }

            return defaultValue;
        }

        public static bool DsMapExists<TKey, TValue>(Dictionary<TKey, TValue>? map, TKey key) where TKey : notnull =>
            map != null && map.ContainsKey(key);

        public static void DsMapDelete<TKey, TValue>(Dictionary<TKey, TValue>? map, TKey key) where TKey : notnull
        {
            if (map != null)
            {
                map.Remove(key);
            }
        }

        public static int DsMapSize<TKey, TValue>(Dictionary<TKey, TValue>? map) where TKey : notnull =>
            map?.Count ?? 0;

        public static void DsMapClear<TKey, TValue>(Dictionary<TKey, TValue>? map) where TKey : notnull =>
            map?.Clear();

        public static void DsMapDestroy<TKey, TValue>(Dictionary<TKey, TValue>? map) where TKey : notnull =>
            map?.Clear();

        // --- Camera / View (view_camera, camera_get_view_*, camera_set_view_*) ---

        private static readonly Dictionary<int, Camera> ViewCameras = new Dictionary<int, Camera>();

        public static void RegisterViewCamera(int index, Camera? camera)
        {
            if (camera == null)
            {
                ViewCameras.Remove(index);
                return;
            }

            ViewCameras[index] = camera;
        }

        public static Camera? ViewCamera(int index = 0)
        {
            if (ViewCameras.TryGetValue(index, out var cam) && cam != null)
            {
                return cam;
            }

            return Camera.main;
        }

        public static float CameraGetViewWidth(Camera? camera = null)
        {
            var cam = camera ?? Camera.main;
            return cam == null ? 0f : cam.orthographicSize * 2f * cam.aspect;
        }

        public static float CameraGetViewHeight(Camera? camera = null)
        {
            var cam = camera ?? Camera.main;
            return cam == null ? 0f : cam.orthographicSize * 2f;
        }

        public static float CameraGetViewX(Camera? camera = null)
        {
            var cam = camera ?? Camera.main;
            return cam == null ? 0f : cam.transform.position.x - (CameraGetViewWidth(cam) * 0.5f);
        }

        public static float CameraGetViewY(Camera? camera = null)
        {
            var cam = camera ?? Camera.main;
            return cam == null ? 0f : cam.transform.position.y - (CameraGetViewHeight(cam) * 0.5f);
        }

        public static void CameraSetViewPos(Camera? camera, float viewX, float viewY)
        {
            var cam = camera ?? Camera.main;
            if (cam == null)
            {
                return;
            }

            var pos = cam.transform.position;
            cam.transform.position = new Vector3(
                viewX + (CameraGetViewWidth(cam) * 0.5f),
                viewY + (CameraGetViewHeight(cam) * 0.5f),
                pos.z);
        }

        public static void CameraSetViewSize(Camera? camera, float width, float height)
        {
            var cam = camera ?? Camera.main;
            if (cam == null || height <= 0f)
            {
                return;
            }

            cam.orthographicSize = height * 0.5f;
            if (width > 0f)
            {
                cam.aspect = width / height;
            }
        }

        // --- Animation Curves (animcurve_get, animcurve_channel_evaluate) ---

        private static readonly Dictionary<string, GmAnimCurveAsset> AnimCurveRegistry = new(StringComparer.OrdinalIgnoreCase);

        public static void RegisterAnimCurve(string curveName, GmAnimCurveAsset? asset)
        {
            if (string.IsNullOrWhiteSpace(curveName) || asset == null)
            {
                return;
            }

            AnimCurveRegistry[curveName] = asset;
        }

        public static GmAnimCurveAsset? GetAnimCurve(string curveName)
        {
            if (string.IsNullOrWhiteSpace(curveName))
            {
                return null;
            }

            return AnimCurveRegistry.TryGetValue(curveName, out var asset) ? asset : null;
        }

        public static void ClearAnimCurves()
        {
            AnimCurveRegistry.Clear();
        }

        public static float AnimCurveChannelEvaluate(AnimationCurve? curve, float position)
        {
            return curve != null ? curve.Evaluate(Mathf.Clamp01(position)) : 0f;
        }

        public static float AnimCurveChannelEvaluate(GmAnimCurveAsset? curveAsset, string channelName, float position)
        {
            return curveAsset != null ? curveAsset.Evaluate(channelName, position) : 0f;
        }

        public static float AnimCurveChannelEvaluate(GmAnimCurveAsset? curveAsset, int channelIndex, float position)
        {
            return curveAsset != null ? curveAsset.Evaluate(channelIndex, position) : 0f;
        }

        public static float AnimCurveChannelEvaluate(string curveName, string channelName, float position)
        {
            var asset = GetAnimCurve(curveName);
            return asset != null ? asset.Evaluate(channelName, position) : 0f;
        }

        public static float AnimCurveChannelEvaluate(string curveName, int channelIndex, float position)
        {
            var asset = GetAnimCurve(curveName);
            return asset != null ? asset.Evaluate(channelIndex, position) : 0f;
        }
    }
}
