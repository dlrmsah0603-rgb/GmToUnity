#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using GmToUnity.Runtime;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GmToUnity.EditorBridge
{
    public enum GmReimportPolicy
    {
        Overwrite = 0,
        PreserveExisting = 1
    }

    /// <summary>
    /// Automatically imports a GmToUnity export bundle (project_ir.json + Sprites/ + Sounds/ + Scripts/)
    /// into Unity sprites, animations, audio clips, tilesets, prefabs, and scenes via AssetDatabase,
    /// TextureImporter, PrefabUtility, Tilemaps, and EditorSceneManager.
    /// Compatible with Unity 2022.3 LTS and Unity 6+.
    /// </summary>
    public static class GmToUnityImporter
    {
        private const long GmsTileIndexMask = 0x7FFFFL;
        private const long GmsTileMirrorBit = 1L << 28;
        private const long GmsTileFlipBit = 1L << 29;
        private const long GmsTileRotateBit = 1L << 30;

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

        public static void ImportFromAssetPath(string irAssetPath, GmReimportPolicy? conflictPolicy = null)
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

            var effectivePolicy = ResolveReimportPolicy(projectIr, packageAssetRoot, conflictPolicy, out var cancelled);
            if (cancelled)
            {
                Debug.Log("[GmToUnity] Import cancelled by user.");
                return;
            }

            try
            {
                // Ensure newly copied sprite/audio files and folders are registered in AssetDatabase before querying importers.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                var spriteLookup = ImportSprites(projectIr, packageAssetRoot, out var spriteFramesLookup);
                var animatorLookup = BuildSpriteAnimations(projectIr, packageAssetRoot, spriteFramesLookup);
                var soundLookup = ImportSounds(projectIr, packageAssetRoot);
                var fontLookup = ImportFonts(projectIr, packageAssetRoot, out var tmpFontsCreated);
                var animCurveLookup = BuildAnimCurves(projectIr, packageAssetRoot);
                var sequenceLookup = BuildSequences(projectIr, packageAssetRoot);
                var tilesetLookup = BuildTilesets(projectIr, packageAssetRoot);
                var prefabLookup = BuildPrefabs(projectIr, packageAssetRoot, spriteLookup, animatorLookup, effectivePolicy, out var prefabsPreserved);
                var scenePaths = BuildScenes(projectIr, packageAssetRoot, prefabLookup, spriteLookup, soundLookup, tilesetLookup, effectivePolicy, out var scenesPreserved);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                var summary = string.Format(
                    "Imported '{0}' (Policy: {1}):\n- Sprites: {2}\n- Animations: {3}\n- Sounds: {4}\n- Fonts: {5} (TMP_FontAsset: {6})\n- AnimCurves: {7}\n- Sequences: {8}\n- Tilesets: {9}\n- Prefabs: {10} (preserved: {11})\n- Scenes: {12} (preserved: {13})",
                    projectIr.projectName,
                    effectivePolicy,
                    spriteLookup.Count,
                    animatorLookup.Count,
                    soundLookup.Count,
                    fontLookup.Count,
                    tmpFontsCreated,
                    animCurveLookup.Count,
                    sequenceLookup.Count,
                    tilesetLookup.Count,
                    prefabLookup.Count,
                    prefabsPreserved,
                    scenePaths.Count,
                    scenesPreserved);

                Debug.Log("[GmToUnity] " + summary.Replace("\n", " "));
                EditorUtility.DisplayDialog("GmToUnity Import Complete", summary, "OK");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("GmToUnity Import Failed", ex.Message, "OK");
            }
        }

        private static GmReimportPolicy ResolveReimportPolicy(
            GmProjectIrDto ir,
            string packageAssetRoot,
            GmReimportPolicy? explicitPolicy,
            out bool cancelled)
        {
            cancelled = false;
            if (explicitPolicy.HasValue)
            {
                return explicitPolicy.Value;
            }

            var existingPrefabs = 0;
            if (ir.objects != null)
            {
                var prefabsFolder = packageAssetRoot + "/Prefabs";
                foreach (var obj in ir.objects)
                {
                    if (obj == null || string.IsNullOrEmpty(obj.name))
                    {
                        continue;
                    }

                    var prefabFullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), string.Format("{0}/{1}.prefab", prefabsFolder, obj.name)));
                    if (File.Exists(prefabFullPath))
                    {
                        existingPrefabs++;
                    }
                }
            }

            var existingScenes = 0;
            if (ir.rooms != null)
            {
                var scenesFolder = packageAssetRoot + "/Scenes";
                foreach (var room in ir.rooms)
                {
                    if (room == null || string.IsNullOrEmpty(room.name))
                    {
                        continue;
                    }

                    var sceneFullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), string.Format("{0}/{1}.unity", scenesFolder, room.name)));
                    if (File.Exists(sceneFullPath))
                    {
                        existingScenes++;
                    }
                }
            }

            if (existingPrefabs == 0 && existingScenes == 0)
            {
                return GmReimportPolicy.Overwrite;
            }

            var message = string.Format(
                "Detected existing imported assets ({0} prefab(s), {1} scene(s)) under '{2}'.\n\nHow would you like to handle existing prefabs and scenes?",
                existingPrefabs,
                existingScenes,
                packageAssetRoot);

            // 0 = Overwrite Existing, 1 = Cancel, 2 = Preserve Existing
            var choice = EditorUtility.DisplayDialogComplex(
                "GmToUnity Reimport Policy",
                message,
                "Overwrite Existing",
                "Cancel",
                "Preserve Existing");

            if (choice == 1)
            {
                cancelled = true;
                return GmReimportPolicy.PreserveExisting;
            }

            return choice == 2 ? GmReimportPolicy.PreserveExisting : GmReimportPolicy.Overwrite;
        }

        private static Dictionary<string, Sprite> ImportSprites(
            GmProjectIrDto ir,
            string packageAssetRoot,
            out Dictionary<string, List<Sprite>> allFramesLookup)
        {
            var result = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            allFramesLookup = new Dictionary<string, List<Sprite>>(StringComparer.OrdinalIgnoreCase);
            var orderedFramePaths = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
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

                    var frameList = new List<string>();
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

                        frameList.Add(frameAssetPath);
                    }

                    if (frameList.Count > 0)
                    {
                        orderedFramePaths[spriteDto.name] = frameList;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            // Pass 2: Synchronously refresh before loading generated Sprite sub-assets.
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (var kvp in orderedFramePaths)
            {
                var loadedFrames = new List<Sprite>();
                foreach (var path in kvp.Value)
                {
                    var loadedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (loadedSprite != null)
                    {
                        loadedFrames.Add(loadedSprite);
                    }
                }

                if (loadedFrames.Count > 0)
                {
                    result[kvp.Key] = loadedFrames[0];
                    allFramesLookup[kvp.Key] = loadedFrames;
                }
            }

            return result;
        }

        private static Dictionary<string, RuntimeAnimatorController> BuildSpriteAnimations(
            GmProjectIrDto ir,
            string packageAssetRoot,
            Dictionary<string, List<Sprite>> spriteFramesLookup)
        {
            var controllers = new Dictionary<string, RuntimeAnimatorController>(StringComparer.OrdinalIgnoreCase);
            if (ir.sprites == null)
            {
                return controllers;
            }

            var animationsFolder = packageAssetRoot + "/Animations";
            var createdFolder = false;

            foreach (var spriteDto in ir.sprites)
            {
                if (spriteDto == null || string.IsNullOrEmpty(spriteDto.name))
                {
                    continue;
                }

                if (!spriteFramesLookup.TryGetValue(spriteDto.name, out var frames) || frames.Count < 2)
                {
                    continue;
                }

                if (!createdFolder)
                {
                    EnsureUnityFolderExists(animationsFolder);
                    createdFolder = true;
                }

                var fps = spriteDto.playbackSpeed > 0f ? spriteDto.playbackSpeed : 15f;
                var clip = new AnimationClip
                {
                    frameRate = fps
                };

                var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                var binding = new EditorCurveBinding
                {
                    type = typeof(SpriteRenderer),
                    path = string.Empty,
                    propertyName = "m_Sprite"
                };

                var keyframes = new ObjectReferenceKeyframe[frames.Count];
                for (var i = 0; i < frames.Count; i++)
                {
                    keyframes[i] = new ObjectReferenceKeyframe
                    {
                        time = i / fps,
                        value = frames[i]
                    };
                }

                AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

                var clipPath = string.Format("{0}/{1}.anim", animationsFolder, spriteDto.name);
                var existingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (existingClip != null)
                {
                    AssetDatabase.DeleteAsset(clipPath);
                }

                AssetDatabase.CreateAsset(clip, clipPath);

                var controllerPath = string.Format("{0}/{1}.controller", animationsFolder, spriteDto.name);
                var existingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                if (existingController != null)
                {
                    AssetDatabase.DeleteAsset(controllerPath);
                }

                var controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
                if (controller != null)
                {
                    controllers[spriteDto.name] = controller;
                }
            }

            return controllers;
        }

        private static Dictionary<string, AudioClip> ImportSounds(GmProjectIrDto ir, string packageAssetRoot)
        {
            var result = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
            if (ir.sounds == null)
            {
                return result;
            }

            foreach (var soundDto in ir.sounds)
            {
                if (soundDto == null || string.IsNullOrEmpty(soundDto.name) || string.IsNullOrEmpty(soundDto.soundFileName))
                {
                    continue;
                }

                var audioAssetPath = string.Format("{0}/Sounds/{1}/{2}", packageAssetRoot, soundDto.name, soundDto.soundFileName);
                var importer = AssetImporter.GetAtPath(audioAssetPath) as AudioImporter;
                if (importer != null)
                {
                    var sampleSettings = importer.defaultSampleSettings;
                    sampleSettings.preloadAudioData = soundDto.preload;
                    importer.defaultSampleSettings = sampleSettings;
                    importer.SaveAndReimport();
                }

                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(audioAssetPath);
                if (clip != null)
                {
                    result[soundDto.name] = clip;
                }
            }

            return result;
        }

        private static Dictionary<string, Font> ImportFonts(
            GmProjectIrDto ir,
            string packageAssetRoot,
            out int tmpFontsCreated)
        {
            tmpFontsCreated = 0;
            var result = new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);
            if (ir.fonts == null || ir.fonts.Count == 0)
            {
                return result;
            }

            var tmpFontAssetType = ResolveTypeByFullName("TMPro.TMP_FontAsset");
            System.Reflection.MethodInfo createTmpMethod = null;
            if (tmpFontAssetType != null)
            {
                createTmpMethod = tmpFontAssetType.GetMethod(
                    "CreateFontAsset",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                    null,
                    new[] { typeof(Font) },
                    null);
            }

            foreach (var fontDto in ir.fonts)
            {
                if (fontDto == null || string.IsNullOrEmpty(fontDto.name))
                {
                    continue;
                }

                var fontAssetPath = ResolveCopiedFontAssetPath(packageAssetRoot, fontDto);
                if (string.IsNullOrEmpty(fontAssetPath))
                {
                    continue;
                }

                var importer = AssetImporter.GetAtPath(fontAssetPath) as TrueTypeFontImporter;
                if (importer != null)
                {
                    importer.fontSize = Mathf.Max(1, Mathf.RoundToInt(fontDto.size > 0f ? fontDto.size : 12f));
                    importer.SaveAndReimport();
                }

                var font = AssetDatabase.LoadAssetAtPath<Font>(fontAssetPath);
                if (font == null)
                {
                    continue;
                }

                result[fontDto.name] = font;

                if (createTmpMethod != null)
                {
                    try
                    {
                        var tmpAsset = createTmpMethod.Invoke(null, new object[] { font }) as UnityEngine.Object;
                        if (tmpAsset != null)
                        {
                            var tmpAssetPath = string.Format("{0}/Fonts/{1}/{1}_SDF.asset", packageAssetRoot, fontDto.name);
                            var existingTmp = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(tmpAssetPath);
                            if (existingTmp != null)
                            {
                                AssetDatabase.DeleteAsset(tmpAssetPath);
                            }

                            AssetDatabase.CreateAsset(tmpAsset, tmpAssetPath);

                            // Persist generated TMP material and atlas texture sub-assets when present.
                            AttachTmpSubAssetIfPresent(tmpAsset, tmpFontAssetType, "material");
                            AttachTmpSubAssetIfPresent(tmpAsset, tmpFontAssetType, "atlasTexture");

                            EditorUtility.SetDirty(tmpAsset);
                            tmpFontsCreated++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning(string.Format("[GmToUnity] Failed to create TMP_FontAsset for '{0}': {1}", fontDto.name, ex.Message));
                    }
                }
            }

            return result;
        }

        private static string ResolveCopiedFontAssetPath(string packageAssetRoot, GmFontIrDto fontDto)
        {
            if (!string.IsNullOrEmpty(fontDto.relativeTtfPath))
            {
                var fileName = Path.GetFileName(fontDto.relativeTtfPath);
                if (!string.IsNullOrEmpty(fileName))
                {
                    var candidate = string.Format("{0}/Fonts/{1}/{2}", packageAssetRoot, fontDto.name, fileName);
                    var fullCandidate = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), candidate));
                    if (File.Exists(fullCandidate))
                    {
                        return candidate;
                    }
                }
            }

            var fontFolderAsset = string.Format("{0}/Fonts/{1}", packageAssetRoot, fontDto.name);
            var fontFolderFull = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), fontFolderAsset));
            if (Directory.Exists(fontFolderFull))
            {
                foreach (var file in Directory.GetFiles(fontFolderFull))
                {
                    var ext = Path.GetExtension(file);
                    if (string.Equals(ext, ".ttf", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ext, ".otf", StringComparison.OrdinalIgnoreCase))
                    {
                        return fontFolderAsset + "/" + Path.GetFileName(file);
                    }
                }
            }

            return null;
        }

        private static void AttachTmpSubAssetIfPresent(UnityEngine.Object tmpAsset, Type tmpFontAssetType, string propertyName)
        {
            var prop = tmpFontAssetType.GetProperty(propertyName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (prop == null)
            {
                return;
            }

            var subObj = prop.GetValue(tmpAsset, null) as UnityEngine.Object;
            if (subObj != null)
            {
                AssetDatabase.AddObjectToAsset(subObj, tmpAsset);
            }
        }

        private static Dictionary<string, GmAnimCurveAsset> BuildAnimCurves(GmProjectIrDto ir, string packageAssetRoot)
        {
            var result = new Dictionary<string, GmAnimCurveAsset>(StringComparer.OrdinalIgnoreCase);
            if (ir.animCurves == null || ir.animCurves.Count == 0)
            {
                return result;
            }

            var curvesFolder = packageAssetRoot + "/AnimCurves";
            EnsureUnityFolderExists(curvesFolder);

            foreach (var curveDto in ir.animCurves)
            {
                if (curveDto == null || string.IsNullOrEmpty(curveDto.name))
                {
                    continue;
                }

                var assetPath = string.Format("{0}/{1}.asset", curvesFolder, curveDto.name);
                var existing = AssetDatabase.LoadAssetAtPath<GmAnimCurveAsset>(assetPath);
                var isNew = existing == null;
                var asset = existing != null ? existing : ScriptableObject.CreateInstance<GmAnimCurveAsset>();
                asset.curveName = curveDto.name;
                asset.functionType = curveDto.functionType;
                asset.channels = new List<GmAnimCurveChannel>();

                if (curveDto.channels != null)
                {
                    foreach (var chDto in curveDto.channels)
                    {
                        if (chDto == null)
                        {
                            continue;
                        }

                        var animCurve = BuildUnityAnimationCurve(chDto.points, curveDto.functionType);
                        asset.channels.Add(new GmAnimCurveChannel
                        {
                            channelName = string.IsNullOrEmpty(chDto.name) ? "channel_" + asset.channels.Count : chDto.name,
                            curve = animCurve
                        });
                    }
                }

                if (isNew)
                {
                    AssetDatabase.CreateAsset(asset, assetPath);
                }
                else
                {
                    EditorUtility.SetDirty(asset);
                }

                result[curveDto.name] = asset;
            }

            return result;
        }

        private static AnimationCurve BuildUnityAnimationCurve(List<GmAnimCurvePointIrDto> points, int functionType)
        {
            if (points == null || points.Count == 0)
            {
                return new AnimationCurve();
            }

            var sorted = new List<GmAnimCurvePointIrDto>();
            foreach (var pt in points)
            {
                if (pt != null)
                {
                    sorted.Add(pt);
                }
            }

            sorted.Sort((a, b) => a.x.CompareTo(b.x));
            var keyframes = new Keyframe[sorted.Count];

            for (var i = 0; i < sorted.Count; i++)
            {
                var pt = sorted[i];
                float inTangent = 0f;
                float outTangent = 0f;

                if (functionType == 2)
                {
                    // Bezier handles (th0/tv0 = incoming delta, th1/tv1 = outgoing delta)
                    inTangent = Mathf.Abs(pt.th0) > 1e-5f ? pt.tv0 / pt.th0 : 0f;
                    outTangent = Mathf.Abs(pt.th1) > 1e-5f ? pt.tv1 / pt.th1 : 0f;
                }
                else if (functionType == 0)
                {
                    // Linear slopes
                    if (i > 0)
                    {
                        var dx = pt.x - sorted[i - 1].x;
                        inTangent = Mathf.Abs(dx) > 1e-5f ? (pt.y - sorted[i - 1].y) / dx : 0f;
                    }
                    if (i + 1 < sorted.Count)
                    {
                        var dx = sorted[i + 1].x - pt.x;
                        outTangent = Mathf.Abs(dx) > 1e-5f ? (sorted[i + 1].y - pt.y) / dx : 0f;
                    }
                }
                else
                {
                    // Smooth (Catmull-Rom) central difference tangent
                    if (i > 0 && i + 1 < sorted.Count)
                    {
                        var dx = sorted[i + 1].x - sorted[i - 1].x;
                        var slope = Mathf.Abs(dx) > 1e-5f ? (sorted[i + 1].y - sorted[i - 1].y) / dx : 0f;
                        inTangent = slope;
                        outTangent = slope;
                    }
                }

                keyframes[i] = new Keyframe(pt.x, pt.y, inTangent, outTangent);
            }

            return new AnimationCurve(keyframes);
        }

        private static Dictionary<string, RuntimeAnimatorController> BuildSequences(GmProjectIrDto ir, string packageAssetRoot)
        {
            var controllers = new Dictionary<string, RuntimeAnimatorController>(StringComparer.OrdinalIgnoreCase);
            if (ir.sequences == null || ir.sequences.Count == 0)
            {
                return controllers;
            }

            var sequencesFolder = packageAssetRoot + "/Sequences";
            EnsureUnityFolderExists(sequencesFolder);

            foreach (var seq in ir.sequences)
            {
                if (seq == null || string.IsNullOrEmpty(seq.name))
                {
                    continue;
                }

                var fps = seq.playbackSpeed > 0f ? seq.playbackSpeed : 30f;
                var clip = new AnimationClip
                {
                    frameRate = fps
                };

                var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = seq.playbackMode == 1 || seq.playbackMode == 2;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                if (seq.tracks != null)
                {
                    foreach (var track in seq.tracks)
                    {
                        if (track == null)
                        {
                            continue;
                        }

                        var path = track.trackPath ?? string.Empty;

                        if (track.positionKeyframes != null && track.positionKeyframes.Count > 0)
                        {
                            var posX = new AnimationCurve();
                            var posY = new AnimationCurve();
                            var posZ = new AnimationCurve();
                            foreach (var kf in track.positionKeyframes)
                            {
                                if (kf == null) continue;
                                posX.AddKey(kf.timeSeconds, kf.unityX);
                                posY.AddKey(kf.timeSeconds, kf.unityY);
                                posZ.AddKey(kf.timeSeconds, 0f);
                            }

                            clip.SetCurve(path, typeof(Transform), "localPosition.x", posX);
                            clip.SetCurve(path, typeof(Transform), "localPosition.y", posY);
                            clip.SetCurve(path, typeof(Transform), "localPosition.z", posZ);
                        }

                        if (track.scaleKeyframes != null && track.scaleKeyframes.Count > 0)
                        {
                            var scaleX = new AnimationCurve();
                            var scaleY = new AnimationCurve();
                            var scaleZ = new AnimationCurve();
                            foreach (var kf in track.scaleKeyframes)
                            {
                                if (kf == null) continue;
                                scaleX.AddKey(kf.timeSeconds, kf.unityX);
                                scaleY.AddKey(kf.timeSeconds, kf.unityY);
                                scaleZ.AddKey(kf.timeSeconds, 1f);
                            }

                            clip.SetCurve(path, typeof(Transform), "localScale.x", scaleX);
                            clip.SetCurve(path, typeof(Transform), "localScale.y", scaleY);
                            clip.SetCurve(path, typeof(Transform), "localScale.z", scaleZ);
                        }

                        if (track.rotationKeyframes != null && track.rotationKeyframes.Count > 0)
                        {
                            var rotZ = new AnimationCurve();
                            foreach (var kf in track.rotationKeyframes)
                            {
                                if (kf == null) continue;
                                rotZ.AddKey(kf.timeSeconds, kf.value);
                            }

                            clip.SetCurve(path, typeof(Transform), "localEulerAnglesRaw.z", rotZ);
                        }

                        if (track.alphaKeyframes != null && track.alphaKeyframes.Count > 0)
                        {
                            var alphaCurve = new AnimationCurve();
                            foreach (var kf in track.alphaKeyframes)
                            {
                                if (kf == null) continue;
                                alphaCurve.AddKey(kf.timeSeconds, Mathf.Clamp01(kf.value));
                            }

                            clip.SetCurve(path, typeof(SpriteRenderer), "m_Color.a", alphaCurve);
                        }
                    }
                }

                var clipPath = string.Format("{0}/{1}.anim", sequencesFolder, seq.name);
                var existingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (existingClip != null)
                {
                    AssetDatabase.DeleteAsset(clipPath);
                }

                AssetDatabase.CreateAsset(clip, clipPath);

                var controllerPath = string.Format("{0}/{1}.controller", sequencesFolder, seq.name);
                var existingController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                if (existingController != null)
                {
                    AssetDatabase.DeleteAsset(controllerPath);
                }

                var controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
                if (controller != null)
                {
                    controllers[seq.name] = controller;
                }
            }

            return controllers;
        }

        private static Type ResolveTypeByFullName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return null;
            }

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var found = asm.GetType(fullName, throwOnError: false);
                    if (found != null)
                    {
                        return found;
                    }
                }
                catch
                {
                    // Skip dynamic or unreadable assemblies.
                }
            }

            return null;
        }

        private static Dictionary<string, Dictionary<int, TileBase>> BuildTilesets(GmProjectIrDto ir, string packageAssetRoot)
        {
            var result = new Dictionary<string, Dictionary<int, TileBase>>(StringComparer.OrdinalIgnoreCase);
            if (ir.tilesets == null || ir.tilesets.Count == 0 || ir.sprites == null)
            {
                return result;
            }

            var spriteDtos = new Dictionary<string, GmSpriteIrDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in ir.sprites)
            {
                if (s != null && !string.IsNullOrEmpty(s.name))
                {
                    spriteDtos[s.name] = s;
                }
            }

            var ppu = ir.options != null && ir.options.pixelsPerUnit > 0f ? ir.options.pixelsPerUnit : 32f;
            var tilesetsRoot = packageAssetRoot + "/Tilesets";
            EnsureUnityFolderExists(tilesetsRoot);

            foreach (var ts in ir.tilesets)
            {
                if (ts == null || string.IsNullOrEmpty(ts.name) || string.IsNullOrEmpty(ts.spriteName))
                {
                    continue;
                }

                if (!spriteDtos.TryGetValue(ts.spriteName, out var spriteDto) ||
                    spriteDto.frames == null || spriteDto.frames.Count == 0 ||
                    string.IsNullOrEmpty(spriteDto.frames[0].frameId))
                {
                    continue;
                }

                var srcSpriteAssetPath = string.Format("{0}/Sprites/{1}/{2}.png", packageAssetRoot, spriteDto.name, spriteDto.frames[0].frameId);
                var srcFullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), srcSpriteAssetPath));
                if (!File.Exists(srcFullPath))
                {
                    continue;
                }

                var tsFolder = string.Format("{0}/{1}", tilesetsRoot, ts.name);
                var tilesFolder = tsFolder + "/Tiles";
                EnsureUnityFolderExists(tilesFolder);

                var sheetAssetPath = string.Format("{0}/{1}_sheet.png", tsFolder, ts.name);
                var sheetFullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), sheetAssetPath));
                File.Copy(srcFullPath, sheetFullPath, overwrite: true);
                AssetDatabase.ImportAsset(sheetAssetPath, ImportAssetOptions.ForceSynchronousImport);

                var importer = AssetImporter.GetAtPath(sheetAssetPath) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetAssetPath);
                var texW = tex != null ? tex.width : spriteDto.width;
                var texH = tex != null ? tex.height : spriteDto.height;
                var tileW = Math.Max(1, ts.tileWidth);
                var tileH = Math.Max(1, ts.tileHeight);
                var stepX = tileW + Math.Max(0, ts.tileHSep);
                var stepY = tileH + Math.Max(0, ts.tileVSep);

                var metas = new List<SpriteMetaData>();
                var tileIndex = 0;
                for (var yTop = Math.Max(0, ts.tileOffsetY); yTop + tileH <= texH; yTop += stepY)
                {
                    for (var xLeft = Math.Max(0, ts.tileOffsetX); xLeft + tileW <= texW; xLeft += stepX)
                    {
                        var unityY = texH - yTop - tileH;
                        metas.Add(new SpriteMetaData
                        {
                            name = string.Format("{0}_tile_{1}", ts.name, tileIndex),
                            rect = new Rect(xLeft, unityY, tileW, tileH),
                            alignment = (int)SpriteAlignment.Center,
                            pivot = new Vector2(0.5f, 0.5f)
                        });
                        tileIndex++;
                    }
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
#pragma warning disable CS0618
                importer.spritesheet = metas.ToArray();
#pragma warning restore CS0618
                importer.SaveAndReimport();

                var subAssets = AssetDatabase.LoadAllAssetRepresentationsAtPath(sheetAssetPath);
                var tileMap = new Dictionary<int, TileBase>();
                var prefix = ts.name + "_tile_";

                foreach (var sub in subAssets)
                {
                    if (!(sub is Sprite slicedSprite))
                    {
                        continue;
                    }

                    if (!slicedSprite.name.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!int.TryParse(slicedSprite.name.Substring(prefix.Length), out var idx))
                    {
                        continue;
                    }

                    var tileAssetPath = string.Format("{0}/tile_{1}.asset", tilesFolder, idx);
                    var tile = AssetDatabase.LoadAssetAtPath<Tile>(tileAssetPath);
                    if (tile == null)
                    {
                        tile = ScriptableObject.CreateInstance<Tile>();
                        tile.sprite = slicedSprite;
                        AssetDatabase.CreateAsset(tile, tileAssetPath);
                    }
                    else
                    {
                        tile.sprite = slicedSprite;
                        EditorUtility.SetDirty(tile);
                    }

                    tileMap[idx] = tile;
                }

                result[ts.name] = tileMap;
            }

            return result;
        }

        private static Dictionary<string, GameObject> BuildPrefabs(
            GmProjectIrDto ir,
            string packageAssetRoot,
            Dictionary<string, Sprite> spriteLookup,
            Dictionary<string, RuntimeAnimatorController> animatorLookup,
            GmReimportPolicy policy,
            out int preservedCount)
        {
            preservedCount = 0;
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
                if (obj == null || string.IsNullOrEmpty(obj.name))
                {
                    continue;
                }

                var prefabAssetPath = string.Format("{0}/{1}.prefab", prefabsFolder, obj.name);
                if (policy == GmReimportPolicy.PreserveExisting)
                {
                    var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
                    if (existingPrefab != null)
                    {
                        prefabs[obj.name] = existingPrefab;
                        preservedCount++;
                        continue;
                    }
                }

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

                        if (animatorLookup.TryGetValue(obj.spriteName, out var animController))
                        {
                            var animator = go.AddComponent<Animator>();
                            animator.runtimeAnimatorController = animController;
                        }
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
            Dictionary<string, Sprite> spriteLookup,
            Dictionary<string, AudioClip> soundLookup,
            Dictionary<string, Dictionary<int, TileBase>> tilesetLookup,
            GmReimportPolicy policy,
            out int preservedCount)
        {
            preservedCount = 0;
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

            var tilesetDtos = new Dictionary<string, GmTilesetIrDto>(StringComparer.OrdinalIgnoreCase);
            if (ir.tilesets != null)
            {
                foreach (var t in ir.tilesets)
                {
                    if (t != null && !string.IsNullOrEmpty(t.name))
                    {
                        tilesetDtos[t.name] = t;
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
                if (room == null || string.IsNullOrEmpty(room.name))
                {
                    continue;
                }

                var sceneAssetPath = string.Format("{0}/{1}.unity", scenesFolder, room.name);
                var fullScenePath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), sceneAssetPath));
                if (policy == GmReimportPolicy.PreserveExisting && File.Exists(fullScenePath))
                {
                    savedScenePaths.Add(sceneAssetPath);
                    if (buildScenePathSet.Add(sceneAssetPath))
                    {
                        buildScenes.Add(new EditorBuildSettingsScene(sceneAssetPath, true));
                    }

                    preservedCount++;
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
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(room.unityWidth * 0.5f, room.unityHeight * 0.5f, -10f);

                if (soundLookup.Count > 0)
                {
                    PopulateAudioLibrary(ir, soundLookup);
                }

                if (prefabLookup.Count > 0)
                {
                    PopulatePrefabLibrary(ir, prefabLookup);
                }

                if (ir.paths != null && ir.paths.Count > 0)
                {
                    PopulateScenePaths(ir);
                }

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
                        else if (string.Equals(layer.layerType, "GMRTileLayer", StringComparison.OrdinalIgnoreCase))
                        {
                            PopulateTileLayer(layerGo, layer, tilesetLookup, tilesetDtos, ir.options);
                        }

                        if (layer.assets != null && layer.assets.Count > 0)
                        {
                            PopulateAssetLayer(layerGo, layer, spriteLookup);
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

        private static void PopulatePrefabLibrary(GmProjectIrDto ir, Dictionary<string, GameObject> prefabLookup)
        {
            var prefabGo = new GameObject("GmPrefabLibrary");
            var library = prefabGo.AddComponent<GmPrefabLibrary>();

            if (ir.objects != null)
            {
                foreach (var objDto in ir.objects)
                {
                    if (objDto == null || string.IsNullOrEmpty(objDto.name))
                    {
                        continue;
                    }

                    if (prefabLookup.TryGetValue(objDto.name, out var prefab) && prefab != null)
                    {
                        library.prefabs.Add(new GmPrefabEntry
                        {
                            objectName = objDto.name,
                            className = !string.IsNullOrEmpty(objDto.unityClassName) ? objDto.unityClassName : prefab.name,
                            prefab = prefab
                        });
                    }
                }
            }
        }

        private static void PopulateAudioLibrary(GmProjectIrDto ir, Dictionary<string, AudioClip> soundLookup)
        {
            var audioGo = new GameObject("GmAudioLibrary");
            var library = audioGo.AddComponent<GmAudioLibrary>();

            if (ir.sounds == null)
            {
                return;
            }

            foreach (var soundDto in ir.sounds)
            {
                if (soundDto == null || string.IsNullOrEmpty(soundDto.name))
                {
                    continue;
                }

                if (soundLookup.TryGetValue(soundDto.name, out var clip) && clip != null)
                {
                    library.sounds.Add(new GmSoundEntry
                    {
                        soundName = soundDto.name,
                        clip = clip,
                        defaultVolume = soundDto.volume
                    });
                }
            }
        }

        private static void PopulateScenePaths(GmProjectIrDto ir)
        {
            var pathsRoot = new GameObject("GmPaths");
            foreach (var pathDto in ir.paths)
            {
                if (pathDto == null || string.IsNullOrEmpty(pathDto.name))
                {
                    continue;
                }

                var pathGo = new GameObject(pathDto.name);
                pathGo.transform.SetParent(pathsRoot.transform, worldPositionStays: false);
                var comp = pathGo.AddComponent<GmPathComponent>();
                comp.pathName = pathDto.name;
                comp.closed = pathDto.closed;
                comp.smooth = pathDto.kind == 1;
                comp.precision = pathDto.precision;

                if (pathDto.points != null)
                {
                    foreach (var pt in pathDto.points)
                    {
                        if (pt == null)
                        {
                            continue;
                        }

                        comp.points.Add(new GmPathPoint
                        {
                            position = new Vector2(pt.unityX, pt.unityY),
                            speed = pt.speed
                        });
                    }
                }
            }
        }

        private static void PopulateTileLayer(
            GameObject layerGo,
            GmRoomLayerIrDto layer,
            Dictionary<string, Dictionary<int, TileBase>> tilesetLookup,
            Dictionary<string, GmTilesetIrDto> tilesetDtos,
            GmConversionOptionsDto options)
        {
            var tileLayer = layer.tileMap;
            if (tileLayer == null || tileLayer.gridWidth <= 0 || tileLayer.gridHeight <= 0)
            {
                return;
            }

            var ppu = options != null && options.pixelsPerUnit > 0f ? options.pixelsPerUnit : 32f;
            float cellW = 1f;
            float cellH = 1f;
            if (!string.IsNullOrEmpty(tileLayer.tilesetName) && tilesetDtos.TryGetValue(tileLayer.tilesetName, out var tsDto))
            {
                cellW = tsDto.unityTileWidth > 0f ? tsDto.unityTileWidth : Math.Max(1, tsDto.tileWidth) / ppu;
                cellH = tsDto.unityTileHeight > 0f ? tsDto.unityTileHeight : Math.Max(1, tsDto.tileHeight) / ppu;
            }

            var grid = layerGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(cellW, cellH, 0f);
            layerGo.transform.position = new Vector3(
                tileLayer.unityOffsetX,
                tileLayer.unityOffsetY - (tileLayer.gridHeight * cellH),
                0f);

            var tilemapGo = new GameObject(string.IsNullOrEmpty(layer.name) ? "Tilemap" : layer.name + "_Tilemap");
            tilemapGo.transform.SetParent(layerGo.transform, worldPositionStays: false);
            var tilemap = tilemapGo.AddComponent<Tilemap>();
            var renderer = tilemapGo.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = layer.sortingOrder;

            if (string.IsNullOrEmpty(tileLayer.tilesetName) ||
                !tilesetLookup.TryGetValue(tileLayer.tilesetName, out var tilesByIndex) ||
                tilesByIndex.Count == 0)
            {
                return;
            }

            var decodedTiles = DecodeGmsTileData(tileLayer);
            var expectedCount = tileLayer.gridWidth * tileLayer.gridHeight;
            var count = Math.Min(decodedTiles.Count, expectedCount);

            for (var i = 0; i < count; i++)
            {
                var raw = decodedTiles[i];
                var tileIdx = (int)(raw & GmsTileIndexMask);
                if (tileIdx <= 0)
                {
                    continue;
                }

                if (!tilesByIndex.TryGetValue(tileIdx, out var tileAsset) || tileAsset == null)
                {
                    continue;
                }

                var col = i % tileLayer.gridWidth;
                var row = i / tileLayer.gridWidth;
                var cellPos = new Vector3Int(col, tileLayer.gridHeight - 1 - row, 0);
                tilemap.SetTile(cellPos, tileAsset);

                var mirror = (raw & GmsTileMirrorBit) != 0;
                var flip = (raw & GmsTileFlipBit) != 0;
                var rotate90 = (raw & GmsTileRotateBit) != 0;
                if (mirror || flip || rotate90)
                {
                    var scale = new Vector3(mirror ? -1f : 1f, flip ? -1f : 1f, 1f);
                    var rot = rotate90 ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
                    tilemap.SetTileFlags(cellPos, TileFlags.None);
                    tilemap.SetTransformMatrix(cellPos, Matrix4x4.TRS(Vector3.zero, rot, scale));
                }
            }
        }

        private static List<long> DecodeGmsTileData(GmRoomTileLayerIrDto tileLayer)
        {
            if (tileLayer.tileData != null && tileLayer.tileData.Count > 0)
            {
                return tileLayer.tileData;
            }

            var decoded = new List<long>();
            var compressed = tileLayer.tileCompressedData;
            if (compressed == null || compressed.Count == 0)
            {
                return decoded;
            }

            var i = 0;
            while (i < compressed.Count)
            {
                var header = compressed[i++];
                if (header > 0)
                {
                    if (i >= compressed.Count)
                    {
                        break;
                    }

                    var repeatVal = compressed[i++];
                    for (var r = 0; r < header; r++)
                    {
                        decoded.Add(repeatVal);
                    }
                }
                else if (header < 0)
                {
                    var literalCount = -header;
                    for (var l = 0; l < literalCount && i < compressed.Count; l++)
                    {
                        decoded.Add(compressed[i++]);
                    }
                }
            }

            return decoded;
        }

        private static void PopulateAssetLayer(
            GameObject layerGo,
            GmRoomLayerIrDto layer,
            Dictionary<string, Sprite> spriteLookup)
        {
            foreach (var asset in layer.assets)
            {
                if (asset == null || string.IsNullOrEmpty(asset.spriteName))
                {
                    continue;
                }

                if (!spriteLookup.TryGetValue(asset.spriteName, out var sprite) || sprite == null)
                {
                    continue;
                }

                var assetGo = new GameObject(string.IsNullOrEmpty(asset.name) ? asset.spriteName : asset.name);
                assetGo.transform.SetParent(layerGo.transform, worldPositionStays: false);
                assetGo.transform.position = new Vector3(asset.unityX, asset.unityY, 0f);
                assetGo.transform.localScale = new Vector3(asset.scaleX, asset.scaleY, 1f);
                assetGo.transform.localEulerAngles = new Vector3(0f, 0f, asset.rotation);

                var sr = assetGo.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = layer.sortingOrder;
                if (asset.color != null)
                {
                    sr.color = asset.color.ToUnityColor();
                }
            }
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
