#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GmToUnity.Runtime
{
    [Serializable]
    public sealed class GmAnimCurveChannel
    {
        public string channelName = string.Empty;
        public AnimationCurve curve = new AnimationCurve();
    }

    /// <summary>
    /// ScriptableObject representation of a GMS2 Animation Curve (animcurves/*.yy),
    /// storing one UnityEngine.AnimationCurve per GMS2 channel.
    /// </summary>
    public sealed class GmAnimCurveAsset : ScriptableObject
    {
        public string curveName = string.Empty;

        /// <summary>0 = Linear, 1 = Smooth (Catmull-Rom), 2 = Bezier.</summary>
        public int functionType;

        public List<GmAnimCurveChannel> channels = new List<GmAnimCurveChannel>();

        private void OnEnable()
        {
            if (!string.IsNullOrEmpty(curveName))
            {
                GmRuntime.RegisterAnimCurve(curveName, this);
            }
        }

        public AnimationCurve? GetChannel(string channelName)
        {
            if (string.IsNullOrEmpty(channelName) || channels == null)
            {
                return null;
            }

            foreach (var ch in channels)
            {
                if (ch != null && string.Equals(ch.channelName, channelName, StringComparison.OrdinalIgnoreCase))
                {
                    return ch.curve;
                }
            }

            return null;
        }

        public AnimationCurve? GetChannel(int channelIndex)
        {
            if (channels == null || channelIndex < 0 || channelIndex >= channels.Count)
            {
                return null;
            }

            var ch = channels[channelIndex];
            return ch != null ? ch.curve : null;
        }

        public float Evaluate(string channelName, float position)
        {
            var curve = GetChannel(channelName);
            return curve != null ? curve.Evaluate(Mathf.Clamp01(position)) : 0f;
        }

        public float Evaluate(int channelIndex, float position)
        {
            var curve = GetChannel(channelIndex);
            return curve != null ? curve.Evaluate(Mathf.Clamp01(position)) : 0f;
        }
    }
}
