#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using GmToUnity.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GmToUnity.EditorBridge
{
    /// <summary>
    /// Automatically imports a GmToUnity export bundle (project_ir.json + Sprites/ + Scripts/)
    /// into Unity sprites, prefabs, and scenes via AssetDatabase, TextureImporter, PrefabUtility, and EditorSceneManager.
    /// Compatible with Unity 2022.3 LTS and Unity 6+.
    /// </summary>
    public static class GmToUnityImporter
    {
        [MenuItem("Tools/GmToUnity/Import Bundled project_ir.json")]
        public static void ImportBundledProjectIr()
        {
            var irAssetPath = FindBundledProjectIrAssetPath();
            if (string.IsNullOrEmpty(irAssetPath))
            {
                EditorUtility.DisplayDialog(
                    "GmToUnity Importer",
                    "Could not locate project_ir.json next to this package. Use 'Tools > GmToUnity > Import From project_ir.json...' to select it manually.",
                    "OK");
                return;
            }

            ImportFromAssetPath(irAssetPath);
        }

        [MenuItem("Tools/GmToUnity/Import From project_ir.json...")]
        public static void ImportFromFilePicker()
        {
            var selected = EditorUtility.OpenFilePanel("Select GmToUnity project_ir.json", Application.dataPath, "json");
            if (string.IsNullOrEmpty(selected))
            {
                return;
            }

            var assetPath = ToUnityAssetPath(selected);
            if (string.IsNullOrEmpty(assetPath))
            {
                EditorUtility.DisplayDialog(
                    "GmToUnity Importer",
                    "Selected project_ir.json must be located inside this Unity project's Assets/ folder.",
                    "OK");
                return;
            }

            ImportFromAssetPath(assetPath);
        }

        public static void ImportFromAssetPath(string irAssetPath)
        {
            if (EditorApplication.isCompiling)
            {
                Debug.LogWarning("[GmToUnity] Unity is still compiling scripts. Please wait until compilation finishes and retry import.");
                EditorUtility.DisplayDialog(
                    "GmToUnity Importer",
                    "Unity is currently compiling scripts. Please wait for compilation to finish before importing.",
                    "OK");
                return;
            }

            var fullIrPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), irAssetPath));
            if (!File.Exists(fullIrPath))
            {
                Debug.LogError("[GmToUnity] project_ir.json not found: " + fullIrPath);
                return;
            }

            var json = File.ReadAllText(fullIrPath);
            var projectIr = JsonUtility.FromJson<GmProjectIrDto>(json);
            if (projectIr == null)
            {
                Debug.LogError("[GmToUnity] Failed to parse project_ir.json.");
                return;
            }

            var packageAssetRoot = Path.GetDirectoryName(irAssetPath).Replace("\\", "/");
            if (string.IsNullOrEmpty(packageAssetRoot))
            {
                packageAssetRoot = "Assets";
            }

            try
            {
                // Ensure newly copied sprite PNGs and folders are registered in AssetDatabase before querying TextureImporter.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                var spriteLookup = ImportSprites(projectIr, packageAssetRoot);
                var prefabLookup = BuildPrefabs(projectIr, packageAssetRoot, spriteLookup);
                var scenePaths = BuildScenes(projectIr, packageAssetRoot, prefabLookup, spriteLookup);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                var summary = string.Format(
                    "Imported '{0}':\n- Sprites: {1}\n- Prefabs: {2}\n- Scenes: {3}",
                    projectIr.projectName,
                    spriteLookup.Count,
                    prefabLookup.Count,
                    scenePaths.Count);

                Debug.Log("[GmToUnity] " + summary.Replace("\n", " "));
                EditorUtility.DisplayDialog("GmToUnity Import Complete", summary, "OK");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("GmToUnity Import Failed", ex.Message, "OK");
            }
        }

        private static Dictionary<string, Sprite> ImportSprites(GmProjectIrDto ir, string packageAssetRoot)
        {
            var result = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            var firstFramePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (ir.sprites == null)
            {
                return result;
            }

            // Pass 1: Batch TextureImporter configuration changes safely.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var spriteDto in ir.sprites)
                {
                    if (spriteDto == null || spriteDto.frames == null || spriteDto.frames.Count == 0)
                    {
                        continue;
                    }

                    foreach (var frame in spriteDto.frames)
                    {
                        if (frame == null || string.IsNullOrEmpty(frame.frameId))
                        {
                            continue;
                        }

                        var frameAssetPath = string.Format("{0}/Sprites/{1}/{2}.png", packageAssetRoot, spriteDto.name, frame.frameId);
                        var importer = AssetImporter.GetAtPath(frameAssetPath) as TextureImporter;
                        if (importer == null)
                        {
                            continue;
                        }

                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.spritePixelsPerUnit = spriteDto.pixelsPerUnit > 0f
                            ? spriteDto.pixelsPerUnit
                            : (ir.options != null && ir.options.pixelsPerUnit > 0f ? ir.options.pixelsPerUnit : 32f);
                        importer.filterMode = FilterMode.Point;
                        importer.mipmapEnabled = false;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;

                        var settings = new TextureImporterSettings();
                        importer.ReadTextureSettings(settings);
                        settings.spriteAlignment = (int)SpriteAlignment.Custom;
                        settings.spritePivot = new Vector2(spriteDto.pivotX, spriteDto.pivotY);
                        importer.SetTextureSettings(settings);
                        importer.SaveAndReimport();

                        if (!firstFramePaths.ContainsKey(spriteDto.name))
                        {
                            firstFramePaths[spriteDto.name] = frameAssetPath;
                        }
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            // Pass 2: Synchronously refresh before loading generated Sprite sub-assets.
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (var kvp in firstFramePaths)
            {
                var loadedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(kvp.Value);
                if (loadedSprite != null)
                {
                    result[kvp.Key] = loadedSprite;
                }
            }

            return result;
        }

        private static Dictionary<string, GameObject> BuildPrefabs(
            GmProjectIrDto ir,
            string packageAssetRoot,
            Dictionary<string, Sprite> spriteLookup)
        {
            var prefabsFolder = packageAssetRoot + "/Prefabs";
            EnsureUnityFolderExists(prefabsFolder);

            var spriteDtos = new Dictionary<string, GmSpriteIrDto>(StringComparer.OrdinalIgnoreCase);
            if (ir.sprites != null)
            {
                foreach (var s in ir.sprites)
                {
                    if (s != null && !string.IsNullOrEmpty(s.name))
                    {
                        spriteDtos[s.name] = s;
                    }
                }
            }

            var prefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            if (ir.objects == null)
            {
                return prefabs;
            }

            foreach (var obj in ir.objects)
            {
                var go = new GameObject(obj.name);
                try
                {
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.enabled = obj.visible;

                    GmSpriteIrDto spriteDto = null;
                    if (!string.IsNullOrEmpty(obj.spriteName) && spriteLookup.TryGetValue(obj.spriteName, out var sprite))
                    {
                        sr.sprite = sprite;
                        spriteDtos.TryGetValue(obj.spriteName, out spriteDto);
                    }

                    var maskName = !string.IsNullOrEmpty(obj.spriteMaskName) ? obj.spriteMaskName : obj.spriteName;
                    if (!string.IsNullOrEmpty(maskName) && spriteDtos.TryGetValue(maskName, out var maskDto))
                    {
                        spriteDto = maskDto;
                    }

                    if (obj.solid || (obj.physics != null && obj.physics.enabled) || spriteDto != null)
                    {
                        var collider = go.AddComponent<BoxCollider2D>();
                        if (obj.physics != null)
                        {
                            collider.isTrigger = obj.physics.sensor;
                        }

                        if (spriteDto != null)
                        {
                            ApplySpriteBboxToCollider(collider, spriteDto);
                        }
                    }

                    if (obj.physics != null && obj.physics.enabled)
                    {
                        var rb = go.AddComponent<Rigidbody2D>();
                        rb.gravityScale = 0f;
#if UNITY_6000_0_OR_NEWER
                        rb.bodyType = obj.physics.kinematic ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
                        rb.linearDamping = obj.physics.linearDamping;
                        rb.angularDamping = obj.physics.angularDamping;
#else
                        rb.isKinematic = obj.physics.kinematic;
                        rb.drag = obj.physics.linearDamping;
                        rb.angularDrag = obj.physics.angularDamping;
#endif
                    }

                    var componentType = ResolveGeneratedComponentType(obj.unityClassName);
                    if (componentType != null)
                    {
                        var added = go.AddComponent(componentType);
                        if (added is GmBehaviour gmBehaviour)
                        {
                            gmBehaviour.solid = obj.solid;
                            gmBehaviour.visible = obj.visible;
                            gmBehaviour.persistent = obj.persistent;
                        }
                    }
                    else
                    {
                        Debug.LogWarning(string.Format(
                            "[GmToUnity] Script type 'GmToUnity.Generated.{0}' not compiled yet; prefab '{1}' created without behaviour component.",
                            obj.unityClassName,
                            obj.name));
                    }

                    var prefabAssetPath = string.Format("{0}/{1}.prefab", prefabsFolder, obj.name);
                    bool savedSuccess;
                    var prefabAsset = PrefabUtility.SaveAsPrefabAsset(go, prefabAssetPath, out savedSuccess);
                    if (savedSuccess && prefabAsset != null)
                    {
                        prefabs[obj.name] = prefabAsset;
                    }
                    else
                    {
                        Debug.LogError(string.Format("[GmToUnity] Failed to save prefab asset: {0}", prefabAssetPath));
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            return prefabs;
        }

        private static List<string> BuildScenes(
            GmProjectIrDto ir,
            string packageAssetRoot,
            Dictionary<string, GameObject> prefabLookup,
            Dictionary<string, Sprite> spriteLookup)
        {
            var scenesFolder = packageAssetRoot + "/Scenes";
            EnsureUnityFolderExists(scenesFolder);

            var spriteDtos = new Dictionary<string, GmSpriteIrDto>(StringComparer.OrdinalIgnoreCase);
            if (ir.sprites != null)
            {
                foreach (var s in ir.sprites)
                {
                    if (s != null && !string.IsNullOrEmpty(s.name))
                    {
                        spriteDtos[s.name] = s;
                    }
                }
            }

            var savedScenePaths = new List<string>();
            var buildScenes = new List<EditorBuildSettingsScene>();
            var buildScenePathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ir.rooms == null)
            {
                return savedScenePaths;
            }

            var sortedRooms = new List<GmRoomIrDto>(ir.rooms);
            sortedRooms.Sort((a, b) => a.orderIndex.CompareTo(b.orderIndex));

            foreach (var room in sortedRooms)
            {
                if (room == null)
                {
                    continue;
                }

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                // Configure orthographic 2D camera covering the GMS2 room bounds
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = room.unityHeight > 0f ? room.unityHeight * 0.5f : 7.5f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = ResolveRoomBackgroundColor(room);
                camGo.transform.position = new Vector3(room.unityWidth * 0.5f, room.unityHeight * 0.5f, -10f);

                if (!string.IsNullOrEmpty(room.unityBootstrapperClassName))
                {
                    var bootstrapType = ResolveGeneratedComponentType(room.unityBootstrapperClassName);
                    if (bootstrapType != null)
                    {
                        var bootstrapGo = new GameObject(room.unityBootstrapperClassName);
                        bootstrapGo.AddComponent(bootstrapType);
                    }
                }

                if (room.layers != null)
                {
                    foreach (var layer in room.layers)
                    {
                        if (layer == null)
                        {
                            continue;
                        }

                        var layerGo = new GameObject(string.IsNullOrEmpty(layer.name) ? "Layer" : layer.name);
                        layerGo.SetActive(layer.visible);

                        if (string.Equals(layer.layerType, "GMRBackgroundLayer", StringComparison.OrdinalIgnoreCase))
                        {
                            PopulateBackgroundLayer(layerGo, room, layer, spriteLookup, spriteDtos, ir.options);
                        }

                        if (layer.instances == null)
                        {
                            continue;
                        }

                        foreach (var inst in layer.instances)
                        {
                            if (inst == null)
                            {
                                continue;
                            }

                            GameObject spawned = null;
                            if (!string.IsNullOrEmpty(inst.objectName) && prefabLookup.TryGetValue(inst.objectName, out var prefab))
                            {
                                spawned = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
                            }

                            if (spawned == null)
                            {
                                spawned = new GameObject(string.IsNullOrEmpty(inst.instanceName) ? inst.objectName : inst.instanceName);
                            }
                            else if (!string.IsNullOrEmpty(inst.instanceName))
                            {
                                spawned.name = inst.instanceName;
                            }

                            spawned.transform.SetParent(layerGo.transform, worldPositionStays: false);
                            spawned.transform.position = new Vector3(inst.unityX, inst.unityY, 0f);
                            spawned.transform.localScale = new Vector3(inst.scaleX, inst.scaleY, 1f);
                            spawned.transform.localEulerAngles = new Vector3(0f, 0f, inst.rotation);

                            var sr = spawned.GetComponent<SpriteRenderer>();
                            if (sr != null)
                            {
                                sr.sortingOrder = layer.sortingOrder;
                                if (inst.color != null)
                                {
                                    sr.color = inst.color.ToUnityColor();
                                }
                            }

                            var gm = spawned.GetComponent<GmBehaviour>();
                            if (gm != null)
                            {
                                gm.depth = layer.depth;
                            }
                        }
                    }
                }

                var sceneAssetPath = string.Format("{0}/{1}.unity", scenesFolder, room.name);
                if (EditorSceneManager.SaveScene(scene, sceneAssetPath))
                {
                    savedScenePaths.Add(sceneAssetPath);
                    if (buildScenePathSet.Add(sceneAssetPath))
                    {
                        buildScenes.Add(new EditorBuildSettingsScene(sceneAssetPath, true));
                    }
                }
            }

            if (buildScenes.Count > 0)
            {
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }

            return savedScenePaths;
        }

        private static void ApplySpriteBboxToCollider(BoxCollider2D collider, GmSpriteIrDto sprite)
        {
            var ppu = sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : 32f;
            var clampedRight = Math.Max(sprite.bboxLeft, sprite.bboxRight);
            var clampedBottom = Math.Max(sprite.bboxTop, sprite.bboxBottom);
            var widthPx = clampedRight - sprite.bboxLeft + 1;
            var heightPx = clampedBottom - sprite.bboxTop + 1;
            var centerX = (sprite.bboxLeft + clampedRight + 1) * 0.5f;
            var centerY = (sprite.bboxTop + clampedBottom + 1) * 0.5f;

            collider.size = new Vector2(widthPx / ppu, heightPx / ppu);
            collider.offset = new Vector2((centerX - sprite.originX) / ppu, (sprite.originY - centerY) / ppu);
        }

        private static void PopulateBackgroundLayer(
            GameObject layerGo,
            GmRoomIrDto room,
            GmRoomLayerIrDto layer,
            Dictionary<string, Sprite> spriteLookup,
            Dictionary<string, GmSpriteIrDto> spriteDtos,
            GmConversionOptionsDto options)
        {
            var bg = layer.background;
            var spriteName = bg != null && !string.IsNullOrEmpty(bg.spriteName)
                ? bg.spriteName
                : layer.backgroundSpriteName;

            if (string.IsNullOrEmpty(spriteName) || !spriteLookup.TryGetValue(spriteName, out var sprite))
            {
                return;
            }

            spriteDtos.TryGetValue(spriteName, out var spriteDto);
            var ppu = options != null && options.pixelsPerUnit > 0f ? options.pixelsPerUnit : 32f;
            var spriteW = spriteDto != null && spriteDto.unityWidth > 0f
                ? spriteDto.unityWidth
                : (spriteDto != null && spriteDto.width > 0 ? spriteDto.width / ppu : room.unityWidth);
            var spriteH = spriteDto != null && spriteDto.unityHeight > 0f
                ? spriteDto.unityHeight
                : (spriteDto != null && spriteDto.height > 0 ? spriteDto.height / ppu : room.unityHeight);

            var tint = bg != null && bg.color != null
                ? bg.color.ToUnityColor()
                : (layer.color != null ? layer.color.ToUnityColor() : Color.white);

            var hTiled = bg != null && bg.hTiled;
            var vTiled = bg != null && bg.vTiled;
            var stretch = bg != null && bg.stretch;
            var offsetX = bg != null ? bg.offsetX / ppu : 0f;
            var offsetY = bg != null ? bg.offsetY / ppu : 0f;
            var pivotX = spriteDto != null ? spriteDto.pivotX : 0.5f;
            var pivotY = spriteDto != null ? spriteDto.pivotY : 0.5f;

            var tileCols = hTiled && spriteW > 0f ? Math.Max(1, (int)Math.Ceiling(room.unityWidth / spriteW)) : 1;
            var tileRows = vTiled && spriteH > 0f ? Math.Max(1, (int)Math.Ceiling(room.unityHeight / spriteH)) : 1;
            var useTiling = (hTiled || vTiled) && !stretch && (tileCols * tileRows <= 256);

            if (useTiling)
            {
                for (var row = 0; row < tileRows; row++)
                {
                    for (var col = 0; col < tileCols; col++)
                    {
                        var tileGo = new GameObject(string.Format("BgTile_{0}_{1}", col, row));
                        tileGo.transform.SetParent(layerGo.transform, worldPositionStays: false);
                        var leftX = offsetX + (col * spriteW);
                        var topY = room.unityHeight - offsetY - (row * spriteH);
                        tileGo.transform.position = new Vector3(
                            leftX + (spriteW * pivotX),
                            topY - (spriteH * (1f - pivotY)),
                            0f);

                        var sr = tileGo.AddComponent<SpriteRenderer>();
                        sr.sprite = sprite;
                        sr.color = tint;
                        sr.sortingOrder = layer.sortingOrder;
                    }
                }

                return;
            }

            var bgGo = new GameObject(spriteName);
            bgGo.transform.SetParent(layerGo.transform, worldPositionStays: false);

            var scaleX = 1f;
            var scaleY = 1f;
            if (stretch && spriteW > 0f && spriteH > 0f && room.unityWidth > 0f && room.unityHeight > 0f)
            {
                scaleX = room.unityWidth / spriteW;
                scaleY = room.unityHeight / spriteH;
                bgGo.transform.position = new Vector3(
                    room.unityWidth * pivotX,
                    room.unityHeight * pivotY,
                    0f);
            }
            else
            {
                bgGo.transform.position = new Vector3(
                    offsetX + (spriteW * pivotX),
                    room.unityHeight - offsetY - (spriteH * (1f - pivotY)),
                    0f);
            }

            bgGo.transform.localScale = new Vector3(scaleX, scaleY, 1f);

            var bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = sprite;
            bgSr.color = tint;
            bgSr.sortingOrder = layer.sortingOrder;
        }

        private static Color ResolveRoomBackgroundColor(GmRoomIrDto room)
        {
            if (room.layers != null)
            {
                foreach (var layer in room.layers)
                {
                    if (layer != null &&
                        string.Equals(layer.layerType, "GMRBackgroundLayer", StringComparison.OrdinalIgnoreCase) &&
                        layer.color != null)
                    {
                        return layer.color.ToUnityColor();
                    }
                }
            }

            return new Color(0.12f, 0.14f, 0.18f, 1f);
        }

        private static Type ResolveGeneratedComponentType(string unityClassName)
        {
            if (string.IsNullOrEmpty(unityClassName))
            {
                return null;
            }

            var qualifiedName = "GmToUnity.Generated." + unityClassName;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = null;
                try
                {
                    found = asm.GetType(qualifiedName, throwOnError: false);
                }
                catch
                {
                    continue;
                }

                if (found != null && !found.IsAbstract && typeof(MonoBehaviour).IsAssignableFrom(found))
                {
                    return found;
                }
            }

            return null;
        }

        private static string FindBundledProjectIrAssetPath()
        {
            var guids = AssetDatabase.FindAssets("t:Script GmToUnityImporter");
            foreach (var guid in guids)
            {
                var scriptPath = AssetDatabase.GUIDToAssetPath(guid);
                var editorDir = Path.GetDirectoryName(scriptPath);
                var parentDir = string.IsNullOrEmpty(editorDir) ? null : Path.GetDirectoryName(editorDir);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    var candidate = parentDir.Replace("\\", "/") + "/project_ir.json";
                    var fullCandidate = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), candidate));
                    if (File.Exists(fullCandidate))
                    {
                        return candidate;
                    }
                }
            }

            var jsonAssets = AssetDatabase.FindAssets("project_ir");
            foreach (var guid in jsonAssets)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("project_ir.json", StringComparison.OrdinalIgnoreCase))
                {
                    return path;
                }
            }

            return null;
        }

        private static string ToUnityAssetPath(string fullPath)
        {
            var normalizedFull = Path.GetFullPath(fullPath).Replace("\\", "/");
            var normalizedData = Path.GetFullPath(Application.dataPath).Replace("\\", "/");
            if (!normalizedFull.StartsWith(normalizedData, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return "Assets" + normalizedFull.Substring(normalizedData.Length);
        }

        private static void EnsureUnityFolderExists(string assetFolderPath)
        {
            var parts = assetFolderPath.Replace("\\", "/").Split('/');
            if (parts.Length == 0)
            {
                return;
            }

            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
#endif
