using GmToUnity.Core.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GmToUnity.Core.Tests;

public class UnityManagedDllIntegrationTests
{
    [Fact]
    public void Validate_WithUnityManagedDllDirectory_LoadsDiskUnityAssembliesAndValidatesAgainstThem()
    {
        var tempManagedDir = Path.Combine(Path.GetTempPath(), "GmToUnityManagedDllTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempManagedDir);

        try
        {
            var bclRefs = CollectBclReferences();

            // Emit a realistic UnityEngine.CoreModule.dll from the UnityEngine stub source
            var coreDllPath = Path.Combine(tempManagedDir, "UnityEngine.CoreModule.dll");
            EmitAssemblyToDisk(
                "UnityEngine.CoreModule",
                UnityEngineStubSource.Source,
                bclRefs,
                coreDllPath);

            // Emit a second UnityEngine*.dll module containing a distinctive type absent from the built-in stub
            var customModulePath = Path.Combine(tempManagedDir, "UnityEngine.CustomProbeModule.dll");
            var customModuleSource = """
                namespace UnityEngine
                {
                    public static class UnityManagedDllProbe
                    {
                        public static int GetProbeVersion() => 2026;
                    }
                }
                """;
            EmitAssemblyToDisk(
                "UnityEngine.CustomProbeModule",
                customModuleSource,
                [.. bclRefs, MetadataReference.CreateFromImage(File.ReadAllBytes(coreDllPath))],
                customModulePath);

            var testCode = """
                using UnityEngine;
                using GmToUnity.Runtime;

                namespace GmToUnity.Generated
                {
                    public class ObjManagedDllTester : GmBehaviour
                    {
                        public int ProbeValue { get; private set; }

                        protected override void OnCreate()
                        {
                            ProbeValue = UnityManagedDllProbe.GetProbeVersion();
                            GmRuntime.SetGlobal("probe", ProbeValue);
                        }
                    }
                }
                """;

            // 1. Default built-in stub validator does NOT contain UnityManagedDllProbe -> fails with CS0103/CS0246
            var stubValidator = new RoslynCSharpValidator();
            var stubResult = stubValidator.Validate(testCode, "ObjManagedDllTester.cs");
            Assert.False(stubResult.IsValid);
            Assert.Contains(stubResult.Diagnostics, d => d.Message.Contains("UnityManagedDllProbe"));

            // 2. Validator pointed at tempManagedDir loads both UnityEngine*.dll files from disk -> succeeds
            var managedValidator = new RoslynCSharpValidator(new RoslynValidatorOptions
            {
                UnityManagedDllDirectory = tempManagedDir
            });
            var managedResult = managedValidator.Validate(testCode, "ObjManagedDllTester.cs");
            Assert.True(
                managedResult.IsValid,
                string.Join(Environment.NewLine, managedResult.Diagnostics.Select(d => $"{d.Id}: {d.Message}")));
        }
        finally
        {
            if (Directory.Exists(tempManagedDir))
            {
                Directory.Delete(tempManagedDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Validate_WhenUnityManagedDllDirectoryHasNoUnityDlls_FallsBackToBuiltInStub()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), "GmToUnityEmptyManaged_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(emptyDir);

        try
        {
            var validator = new RoslynCSharpValidator(new RoslynValidatorOptions
            {
                UnityManagedDllDirectory = emptyDir
            });

            var code = """
                using UnityEngine;
                using GmToUnity.Runtime;

                namespace GmToUnity.Generated
                {
                    public class ObjFallbackCheck : GmBehaviour
                    {
                        protected override void OnStep()
                        {
                            x += 1f;
                        }
                    }
                }
                """;

            var result = validator.Validate(code, "ObjFallbackCheck.cs");
            Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.Message)));
        }
        finally
        {
            if (Directory.Exists(emptyDir))
            {
                Directory.Delete(emptyDir, recursive: true);
            }
        }
    }

    private static List<MetadataReference> CollectBclReferences()
    {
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

        return refs;
    }

    private static void EmitAssemblyToDisk(
        string assemblyName,
        string sourceCode,
        IReadOnlyList<MetadataReference> references,
        string outputDllPath)
    {
        var tree = CSharpSyntaxTree.ParseText(
            sourceCode,
            CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12),
            path: $"{assemblyName}.cs");

        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var emitResult = compilation.Emit(outputDllPath);
        Assert.True(
            emitResult.Success,
            string.Join(Environment.NewLine, emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString())));
    }
}
