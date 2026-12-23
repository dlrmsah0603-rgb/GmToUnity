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

        public static void AudioPlaySound(AudioSource? source, AudioClip? clip, float volume = 1f)
        {
            if (source != null && clip != null)
            {
                source.PlayOneShot(clip, Mathf.Clamp01(volume));
            }
        }
    }
}
