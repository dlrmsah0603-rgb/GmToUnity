#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GmToUnity.Runtime
{
    [Serializable]
    public sealed class GmPrefabEntry
    {
        public string objectName = string.Empty;
        public string className = string.Empty;
        public GameObject? prefab;
    }

    /// <summary>
    /// Scene-resident registry that binds imported GMS2 object prefabs to
    /// GmBehaviour.InstanceCreateLayer / InstanceCreateDepth so spawned objects
    /// preserve their SpriteRenderer, Collider2D, Rigidbody2D, Animator, and fields.
    /// Populated automatically by GmToUnityImporter.
    /// </summary>
    public sealed class GmPrefabLibrary : MonoBehaviour
    {
        public List<GmPrefabEntry> prefabs = new List<GmPrefabEntry>();

        private void Awake()
        {
            RegisterAll();
        }

        public void RegisterAll()
        {
            if (prefabs == null)
            {
                return;
            }

            foreach (var entry in prefabs)
            {
                if (entry == null || entry.prefab == null)
                {
                    continue;
                }

                GmRuntime.RegisterPrefab(entry.className, entry.prefab);
                if (!string.IsNullOrEmpty(entry.objectName))
                {
                    GmRuntime.RegisterPrefab(entry.objectName, entry.prefab);
                }
            }
        }
    }
}
