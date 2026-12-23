using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GmToUnity.Core.Validation;

/// <summary>
/// Validates transpiled Unity C# code for syntax and semantic errors using Roslyn
/// against .NET 8 BCL, UnityEngine (built-in 2D stub or local Unity Managed DLLs), and GmToUnity.Runtime.
/// </summary>
public sealed class RoslynCSharpValidator : ICSharpValidator
{
    private static readonly CSharpParseOptions ParseOptions =
        CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);

    private readonly RoslynValidatorOptions _options;
    private readonly IReadOnlyList<MetadataReference> _baseReferences;

    public RoslynCSharpValidator(RoslynValidatorOptions? options = null)
    {
        _options = options ?? new RoslynValidatorOptions();
        _baseReferences = BuildBaseReferences(_options.UnityManagedDllDirectory);
    }

    public ValidationResult Validate(string csharpCode, string fileName = "Generated.cs") =>
        Validate(csharpCode, fileName, companionSources: null);

    public ValidationResult Validate(
        string csharpCode,
        string fileName,
        IReadOnlyList<SourceFileInput>? companionSources)
    {
        if (string.IsNullOrWhiteSpace(csharpCode))
        {
            return new ValidationResult(
                false,
                [new ValidationDiagnostic("GMTU001", "Error", "Generated C# source is empty.", 1, 1)]);
        }

        var targetTree = CSharpSyntaxTree.ParseText(csharpCode, ParseOptions, path: fileName);
        var trees = new List<SyntaxTree> { targetTree };

        if (companionSources is not null)
        {
            foreach (var companion in companionSources)
            {
                if (!string.IsNullOrWhiteSpace(companion.Code))
                {
                    trees.Add(CSharpSyntaxTree.ParseText(companion.Code, ParseOptions, path: companion.FileName));
                }
            }
        }

        var compilation = CSharpCompilation.Create(
            assemblyName: $"GmToUnity.Validation.{Guid.NewGuid():N}",
            syntaxTrees: trees,
            references: _baseReferences,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var diagnostics = new List<ValidationDiagnostic>();
        foreach (var diag in compilation.GetDiagnostics())
        {
            var isError = diag.Severity == DiagnosticSeverity.Error;
            var isWarning = _options.TreatWarningsAsErrors && diag.Severity == DiagnosticSeverity.Warning;
            if (!isError && !isWarning)
            {
                continue;
            }

            // Only attribute errors belonging to the target syntax tree (or location-less compilation errors)
            if (diag.Location != Location.None && diag.Location.SourceTree != targetTree)
            {
                continue;
            }

            var lineSpan = diag.Location.GetLineSpan();
            var line = lineSpan.StartLinePosition.Line + 1;
            var col = lineSpan.StartLinePosition.Character + 1;

            diagnostics.Add(new ValidationDiagnostic(
                diag.Id,
                diag.Severity.ToString(),
                diag.GetMessage(),
                line,
                col));
        }

        return new ValidationResult(diagnostics.Count == 0, diagnostics);
    }

    private static IReadOnlyList<MetadataReference> BuildBaseReferences(string? unityManagedDllDir)
    {
        var refs = new List<MetadataReference>();
        var tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (!string.IsNullOrWhiteSpace(tpa))
        {
            foreach (var path in tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var fileName = Path.GetFileName(path);
                if (fileName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
                    fileName.Equals("netstandard.dll", StringComparison.OrdinalIgnoreCase) ||
                    fileName.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase))
                {
                    refs.Add(MetadataReference.CreateFromFile(path));
                }
            }
        }

        var unityRefs = LoadUnityReferences(unityManagedDllDir, refs);
        refs.AddRange(unityRefs);

        var runtimeRef = CompileInMemoryAssembly(
            "GmToUnity.Runtime",
            RuntimeSourceProvider.GetAllRuntimeSources(),
            refs);
        refs.Add(runtimeRef);

        return refs;
    }

    private static IReadOnlyList<MetadataReference> LoadUnityReferences(
        string? unityManagedDllDir,
        IReadOnlyList<MetadataReference> bclRefs)
    {
        if (!string.IsNullOrWhiteSpace(unityManagedDllDir) && Directory.Exists(unityManagedDllDir))
        {
            var unityDlls = Directory.EnumerateFiles(unityManagedDllDir, "UnityEngine*.dll", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .Select(path => (MetadataReference)MetadataReference.CreateFromImage(File.ReadAllBytes(path), filePath: path))
                .ToList();

            if (unityDlls.Count > 0)
            {
                return unityDlls;
            }
        }

        var stubRef = CompileInMemoryAssembly(
            "UnityEngine.Stub",
            [new SourceFileInput("UnityEngineStub.cs", UnityEngineStubSource.Source)],
            bclRefs);

        return [stubRef];
    }

    private static MetadataReference CompileInMemoryAssembly(
        string assemblyName,
        IReadOnlyList<SourceFileInput> sources,
        IReadOnlyList<MetadataReference> references)
    {
        var trees = sources
            .Select(s => CSharpSyntaxTree.ParseText(s.Code, ParseOptions, path: s.FileName))
            .ToArray();

        var compilation = CSharpCompilation.Create(
            assemblyName: assemblyName,
            syntaxTrees: trees,
            references: references,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        using var ms = new MemoryStream();
        var emitResult = compilation.Emit(ms);
        if (!emitResult.Success)
        {
            var errors = string.Join(
                Environment.NewLine,
                emitResult.Diagnostics
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
                    .Select(d => d.ToString()));
            throw new InvalidOperationException($"Failed to compile internal reference '{assemblyName}':{Environment.NewLine}{errors}");
        }

        ms.Position = 0;
        return MetadataReference.CreateFromStream(ms);
    }
}
