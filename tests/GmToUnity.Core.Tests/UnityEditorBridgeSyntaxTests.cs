using GmToUnity.Core.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GmToUnity.Core.Tests;

public class UnityEditorBridgeSyntaxTests
{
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
}
