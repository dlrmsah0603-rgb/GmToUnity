#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GmToUnity.Runtime
{
    [Serializable]
    public sealed class GmPathPoint
    {
        public Vector2 position;
        public float speed = 100f;
    }

    /// <summary>
    /// Stores converted GMS2 Path waypoints in Unity world units.
    /// </summary>
    public sealed class GmPathComponent : MonoBehaviour
    {
        public string pathName = string.Empty;
        public bool closed;
        public bool smooth;
        public int precision = 4;
        public List<GmPathPoint> points = new List<GmPathPoint>();

        public Vector2 Evaluate(float t)
        {
            if (points == null || points.Count == 0)
            {
                return Vector2.zero;
            }

            if (points.Count == 1)
            {
                return points[0].position;
            }

            t = Mathf.Clamp01(t);
            var segmentCount = closed ? points.Count : points.Count - 1;
            var scaled = t * segmentCount;
            var idx = Mathf.Min(Mathf.FloorToInt(scaled), segmentCount - 1);
            var localT = scaled - idx;
            var p0 = points[idx].position;
            var p1 = points[(idx + 1) % points.Count].position;
            return Vector2.Lerp(p0, p1, localT);
        }
    }
}
