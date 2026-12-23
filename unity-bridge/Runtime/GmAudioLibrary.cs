#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GmToUnity.Runtime
{
    [Serializable]
    public sealed class GmSoundEntry
    {
        public string soundName = string.Empty;
        public AudioClip? clip;
        public float defaultVolume = 1f;
    }

    /// <summary>
    /// Scene-resident registry that binds imported GMS2 AudioClips to GmRuntime.AudioPlaySound(soundName).
    /// Populated automatically by GmToUnityImporter.
    /// </summary>
    public sealed class GmAudioLibrary : MonoBehaviour
    {
        public List<GmSoundEntry> sounds = new List<GmSoundEntry>();

        private void Awake()
        {
            RegisterAll();
        }

        public void RegisterAll()
        {
            if (sounds == null)
            {
                return;
            }

            foreach (var entry in sounds)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.soundName) && entry.clip != null)
                {
                    GmRuntime.RegisterSound(entry.soundName, entry.clip, entry.defaultVolume);
                }
            }
        }
    }
}
