using System.Reflection;

namespace GmToUnity.Core.Validation;

/// <summary>
/// Loads the canonical unity-bridge/Runtime/*.cs and unity-bridge/Editor/*.cs sources embedded inside GmToUnity.Core.
/// </summary>
public static class RuntimeSourceProvider
{
    private const string BehaviourResourceName = "GmToUnity.Core.Runtime.GmBehaviour.cs";
    private const string RuntimeResourceName = "GmToUnity.Core.Runtime.GmRuntime.cs";
    private const string AudioLibraryResourceName = "GmToUnity.Core.Runtime.GmAudioLibrary.cs";
    private const string PrefabLibraryResourceName = "GmToUnity.Core.Runtime.GmPrefabLibrary.cs";
    private const string PathComponentResourceName = "GmToUnity.Core.Runtime.GmPathComponent.cs";
    private const string AnimCurveAssetResourceName = "GmToUnity.Core.Runtime.GmAnimCurveAsset.cs";
    private const string EditorIrModelsResourceName = "GmToUnity.Core.Editor.GmToUnityIrModels.cs";
    private const string EditorImporterResourceName = "GmToUnity.Core.Editor.GmToUnityImporter.cs";

    public static string GetGmBehaviourSource() => ReadEmbeddedSource(BehaviourResourceName);

    public static string GetGmRuntimeSource() => ReadEmbeddedSource(RuntimeResourceName);

    public static string GetGmAudioLibrarySource() => ReadEmbeddedSource(AudioLibraryResourceName);

    public static string GetGmPrefabLibrarySource() => ReadEmbeddedSource(PrefabLibraryResourceName);

    public static string GetGmPathComponentSource() => ReadEmbeddedSource(PathComponentResourceName);

    public static string GetGmAnimCurveAssetSource() => ReadEmbeddedSource(AnimCurveAssetResourceName);

    public static string GetEditorIrModelsSource() => ReadEmbeddedSource(EditorIrModelsResourceName);

    public static string GetEditorImporterSource() => ReadEmbeddedSource(EditorImporterResourceName);

    public static IReadOnlyList<SourceFileInput> GetAllRuntimeSources() =>
    [
        new SourceFileInput("GmRuntime.cs", GetGmRuntimeSource()),
        new SourceFileInput("GmBehaviour.cs", GetGmBehaviourSource()),
        new SourceFileInput("GmAudioLibrary.cs", GetGmAudioLibrarySource()),
        new SourceFileInput("GmPrefabLibrary.cs", GetGmPrefabLibrarySource()),
        new SourceFileInput("GmPathComponent.cs", GetGmPathComponentSource()),
        new SourceFileInput("GmAnimCurveAsset.cs", GetGmAnimCurveAssetSource())
    ];

    public static IReadOnlyList<SourceFileInput> GetAllEditorSources() =>
    [
        new SourceFileInput("GmToUnityIrModels.cs", GetEditorIrModelsSource()),
        new SourceFileInput("GmToUnityImporter.cs", GetEditorImporterSource())
    ];

    private static string ReadEmbeddedSource(string resourceName)
    {
        var assembly = typeof(RuntimeSourceProvider).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            var available = string.Join(", ", assembly.GetManifestResourceNames());
            throw new InvalidOperationException(
                $"Embedded runtime resource '{resourceName}' was not found. Available resources: [{available}]");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
