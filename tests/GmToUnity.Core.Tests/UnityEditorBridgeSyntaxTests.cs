using System.Text.Json;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GmToUnity.Core.Tests;

public class UnityEditorBridgeSyntaxTests
{
    private const string UnityEditorStubSource = """
        using System;
        using UnityEngine;

        namespace UnityEditor
        {
            public enum ImportAssetOptions
            {
                Default = 0,
                ForceUpdate = 1,
                ForceSynchronousImport = 8
            }

            public enum TextureImporterType
            {
                Default = 0,
                Sprite = 8
            }

            public enum SpriteImportMode
            {
                None = 0,
                Single = 1,
                Multiple = 2
            }

            public enum TextureImporterCompression
            {
                Uncompressed = 0,
                Compressed = 1
            }

            public sealed class TextureImporterSettings
            {
                public int spriteAlignment { get; set; }
                public Vector2 spritePivot { get; set; }
            }

            public class AssetImporter : UnityEngine.Object
            {
                public static AssetImporter GetAtPath(string path) => null;
                public void SaveAndReimport() { }
            }

            public struct SpriteMetaData
            {
                public string name;
                public Rect rect;
                public int alignment;
                public Vector2 pivot;
            }

            public struct AudioImporterSampleSettings
            {
                public bool preloadAudioData;
            }

            public sealed class AudioImporter : AssetImporter
            {
                public AudioImporterSampleSettings defaultSampleSettings { get; set; }
            }

            public sealed class TextureImporter : AssetImporter
            {
                public TextureImporterType textureType { get; set; }
                public SpriteImportMode spriteImportMode { get; set; }
                public float spritePixelsPerUnit { get; set; }
                public FilterMode filterMode { get; set; }
                public bool mipmapEnabled { get; set; }
                public TextureImporterCompression textureCompression { get; set; }
                public SpriteMetaData[] spritesheet { get; set; } = Array.Empty<SpriteMetaData>();
                public void ReadTextureSettings(TextureImporterSettings dest) { }
                public void SetTextureSettings(TextureImporterSettings src) { }
            }

            public sealed class AnimationClipSettings
            {
                public bool loopTime { get; set; }
            }

            public struct EditorCurveBinding
            {
                public Type type;
                public string path;
                public string propertyName;
            }

            public struct ObjectReferenceKeyframe
            {
                public float time;
                public UnityEngine.Object value;
            }

            public static class AnimationUtility
            {
                public static AnimationClipSettings GetAnimationClipSettings(AnimationClip clip) => new AnimationClipSettings();
                public static void SetAnimationClipSettings(AnimationClip clip, AnimationClipSettings settings) { }
                public static void SetObjectReferenceCurve(AnimationClip clip, EditorCurveBinding binding, ObjectReferenceKeyframe[] keyframes) { }
            }

            public sealed class TrueTypeFontImporter : AssetImporter
            {
                public int fontSize { get; set; }
            }

            public static class AssetDatabase
            {
                public static void StartAssetEditing() { }
                public static void StopAssetEditing() { }
                public static void Refresh() { }
                public static void Refresh(ImportAssetOptions options) { }
                public static void ImportAsset(string path, ImportAssetOptions options = ImportAssetOptions.Default) { }
                public static void CreateAsset(UnityEngine.Object asset, string path) { }
                public static void AddObjectToAsset(UnityEngine.Object objectToAdd, UnityEngine.Object assetObject) { }
                public static void AddObjectToAsset(UnityEngine.Object objectToAdd, string path) { }
                public static bool DeleteAsset(string path) => true;
                public static void SaveAssets() { }
                public static bool IsValidFolder(string path) => true;
                public static string CreateFolder(string parentFolder, string newFolderName) => parentFolder + "/" + newFolderName;
                public static string[] FindAssets(string filter) => Array.Empty<string>();
                public static string GUIDToAssetPath(string guid) => string.Empty;
                public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object => null;
                public static UnityEngine.Object[] LoadAllAssetRepresentationsAtPath(string assetPath) => Array.Empty<UnityEngine.Object>();
            }

            public static class PrefabUtility
            {
                public static GameObject SaveAsPrefabAsset(GameObject instanceRoot, string assetPath, out bool success)
                {
                    success = true;
                    return instanceRoot;
                }

                public static UnityEngine.Object InstantiatePrefab(UnityEngine.Object assetComponentOrGameObject, UnityEngine.SceneManagement.Scene destinationScene) => assetComponentOrGameObject;
            }

            public static class EditorUtility
            {
                public static void DisplayDialog(string title, string message, string ok) { }
                public static int DisplayDialogComplex(string title, string message, string ok, string cancel, string alt) => 0;
                public static string OpenFilePanel(string title, string directory, string extension) => string.Empty;
                public static void SetDirty(UnityEngine.Object target) { }
            }

            public static class EditorApplication
            {
                public static bool isCompiling => false;
            }

            public sealed class EditorBuildSettingsScene
            {
                public string path { get; set; }
                public bool enabled { get; set; }
                public EditorBuildSettingsScene(string path, bool enabled)
                {
                    this.path = path;
                    this.enabled = enabled;
                }
            }

            public static class EditorBuildSettings
            {
                public static EditorBuildSettingsScene[] scenes { get; set; } = Array.Empty<EditorBuildSettingsScene>();
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class MenuItemAttribute : Attribute
            {
                public MenuItemAttribute(string itemName) { }
            }
        }

        namespace UnityEditor.Animations
        {
            public sealed class AnimatorController : RuntimeAnimatorController
            {
                public static AnimatorController CreateAnimatorControllerAtPathWithClip(string path, AnimationClip clip) => new AnimatorController();
            }
        }

        namespace UnityEditor.SceneManagement
        {
            public enum NewSceneSetup { EmptyScene = 0, DefaultGameObjects = 1 }
            public enum NewSceneMode { Single = 0, Additive = 1 }

            public static class EditorSceneManager
            {
                public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup setup, NewSceneMode mode) => default;
                public static bool SaveScene(UnityEngine.SceneManagement.Scene scene, string dstScenePath) => true;
            }
        }
        """;

    [Fact]
    public void EditorBridgeSources_HaveValidCSharpSyntax_WithUnityEditorDefine()
    {
        var parseOptions = CSharpParseOptions.Default
            .WithLanguageVersion(LanguageVersion.CSharp9)
            .WithPreprocessorSymbols("UNITY_EDITOR", "UNITY_6000_0_OR_NEWER");

        foreach (var src in RuntimeSourceProvider.GetAllEditorSources())
        {
            var tree = CSharpSyntaxTree.ParseText(src.Code, parseOptions, path: src.FileName);
            var errors = tree.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .ToList();

            Assert.Empty(errors);
        }
    }

    [Fact]
    public void EditorIrModels_PassRoslynSemanticValidationAgainstUnityEngineStub()
    {
        var validator = new RoslynCSharpValidator();
        var modelsCode = RuntimeSourceProvider.GetEditorIrModelsSource();

        var result = validator.Validate(modelsCode, "GmToUnityIrModels.cs");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.Message)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EditorBridgeSources_PassFullSemanticCompilation_ForUnity2022AndUnity6(bool isUnity6)
    {
        var symbols = isUnity6
            ? new[] { "UNITY_EDITOR", "UNITY_6000_0_OR_NEWER" }
            : new[] { "UNITY_EDITOR" };

        var parseOptions = CSharpParseOptions.Default
            .WithLanguageVersion(LanguageVersion.CSharp9)
            .WithPreprocessorSymbols(symbols);

        var refs = new List<MetadataReference>();
        var tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        Assert.False(string.IsNullOrWhiteSpace(tpa));
        foreach (var path in tpa!.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var fileName = Path.GetFileName(path);
            if (fileName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("netstandard.dll", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase))
            {
                refs.Add(MetadataReference.CreateFromFile(path));
            }
        }

        // Compile UnityEngine + UnityEditor stubs with C# 12 (stub uses target-typed new / collection syntax),
        // then compile Runtime + Editor bridge scripts strictly under C# 9 (Unity 2022.3 LTS baseline).
        var stubTrees = new[]
        {
            CSharpSyntaxTree.ParseText(UnityEngineStubSource.Source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12), path: "UnityEngineStub.cs"),
            CSharpSyntaxTree.ParseText(UnityEditorStubSource, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12), path: "UnityEditorStub.cs")
        };

        var stubCompilation = CSharpCompilation.Create(
            "UnityStubs.EditorTest",
            stubTrees,
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stubMs = new MemoryStream();
        var stubEmit = stubCompilation.Emit(stubMs);
        Assert.True(stubEmit.Success, string.Join(Environment.NewLine, stubEmit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString())));
        stubMs.Position = 0;
        refs.Add(MetadataReference.CreateFromStream(stubMs));

        var bridgeTrees = RuntimeSourceProvider.GetAllRuntimeSources()
            .Concat(RuntimeSourceProvider.GetAllEditorSources())
            .Select(s => CSharpSyntaxTree.ParseText(s.Code, parseOptions, path: s.FileName))
            .ToArray();

        var bridgeCompilation = CSharpCompilation.Create(
            isUnity6 ? "GmToUnity.Bridge.Unity6" : "GmToUnity.Bridge.Unity2022",
            bridgeTrees,
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = bridgeCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToList();

        Assert.Empty(errors);
    }

    [Fact]
    public void EditorImporter_EnforcesSafeTwoPassSpriteRefreshAndCompileGuard()
    {
        var importerSrc = RuntimeSourceProvider.GetEditorImporterSource();

        Assert.Contains("EditorApplication.isCompiling", importerSrc);
        Assert.Contains("finally", importerSrc);
        Assert.Contains("AssetDatabase.StopAssetEditing()", importerSrc);
        Assert.Contains("AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport)", importerSrc);
        Assert.Contains("LoadAssetAtPath<Sprite>", importerSrc);
        Assert.Contains("unityBootstrapperClassName", importerSrc);
        Assert.Contains("SaveAsPrefabAsset(go, prefabAssetPath, out savedSuccess)", importerSrc);
        Assert.Contains("enum GmReimportPolicy", importerSrc);
        Assert.Contains("GmReimportPolicy.PreserveExisting", importerSrc);
        Assert.Contains("EditorUtility.DisplayDialogComplex", importerSrc);
        Assert.DoesNotContain("UnityEngine.Object.DestroyImmediate(go); }", importerSrc);
    }

    [Fact]
    public void EditorIrDtoFields_MatchProjectIrSerializerCamelCaseKeys()
    {
        var yypPath = FindSampleYypPath();
        var project = new GmsProjectLoader().Load(yypPath);
        var json = ProjectIrSerializer.Serialize(project);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.True(root.TryGetProperty("projectName", out _));
        Assert.True(root.TryGetProperty("options", out var opts));
        Assert.True(opts.TryGetProperty("pixelsPerUnit", out _));

        var sprite = root.GetProperty("sprites")[0];
        Assert.True(sprite.TryGetProperty("unityWidth", out _));
        Assert.True(sprite.TryGetProperty("unityHeight", out _));
        Assert.True(sprite.TryGetProperty("colliderOffsetX", out _));
        Assert.True(sprite.TryGetProperty("colliderOffsetY", out _));
        Assert.True(sprite.TryGetProperty("colliderSizeX", out _));
        Assert.True(sprite.TryGetProperty("colliderSizeY", out _));
        Assert.True(sprite.TryGetProperty("pivotX", out _));
        Assert.True(sprite.TryGetProperty("pivotY", out _));

        var room = root.GetProperty("rooms")[0];
        Assert.True(room.TryGetProperty("unityBootstrapperClassName", out _));
        Assert.True(room.TryGetProperty("layers", out _));

        var obj = root.GetProperty("objects").EnumerateArray()
            .First(e => e.GetProperty("name").GetString() == "obj_player");
        Assert.True(obj.TryGetProperty("unityClassName", out _));
        Assert.True(obj.TryGetProperty("spriteName", out _));
    }

    private static string FindSampleYypPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var slnPath = Path.Combine(dir.FullName, "GmToUnity.sln");
            if (File.Exists(slnPath))
            {
                return Path.Combine(dir.FullName, "samples", "SampleGms2Game", "SampleGms2Game.yyp");
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing GmToUnity.sln.");
    }
}
