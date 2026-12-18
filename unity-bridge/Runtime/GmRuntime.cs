#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        public static bool KeyboardCheck(KeyCode key) => Input.GetKey(key);

        public static bool KeyboardCheckPressed(KeyCode key) => Input.GetKeyDown(key);

        public static bool KeyboardCheckReleased(KeyCode key) => Input.GetKeyUp(key);

        public static bool MouseCheckButton(int button) => Input.GetMouseButton(button);

        public static bool MouseCheckButtonPressed(int button) => Input.GetMouseButtonDown(button);

        public static bool MouseCheckButtonReleased(int button) => Input.GetMouseButtonUp(button);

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
