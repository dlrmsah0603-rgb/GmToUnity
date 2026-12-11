using System.Reflection;

namespace GmToUnity.Core.Validation;

/// <summary>
/// Loads the canonical unity-bridge/Runtime/*.cs sources embedded inside GmToUnity.Core.
/// </summary>
public static class RuntimeSourceProvider
{
    private const string BehaviourResourceName = "GmToUnity.Core.Runtime.GmBehaviour.cs";
    private const string RuntimeResourceName = "GmToUnity.Core.Runtime.GmRuntime.cs";

    public static string GetGmBehaviourSource() => ReadEmbeddedSource(BehaviourResourceName);

    public static string GetGmRuntimeSource() => ReadEmbeddedSource(RuntimeResourceName);

    public static IReadOnlyList<SourceFileInput> GetAllRuntimeSources() =>
    [
        new SourceFileInput("GmRuntime.cs", GetGmRuntimeSource()),
        new SourceFileInput("GmBehaviour.cs", GetGmBehaviourSource())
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
