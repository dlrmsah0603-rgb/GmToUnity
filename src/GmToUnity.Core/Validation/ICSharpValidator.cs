namespace GmToUnity.Core.Validation;

public sealed record SourceFileInput(string FileName, string Code);

public sealed record ValidationDiagnostic(
    string Id,
    string Severity,
    string Message,
    int Line,
    int Column);

public sealed record ValidationResult(
    bool IsValid,
    IReadOnlyList<ValidationDiagnostic> Diagnostics);

/// <summary>
/// Abstraction for Roslyn-based static syntax and semantic C# verification.
/// </summary>
public interface ICSharpValidator
{
    ValidationResult Validate(string csharpCode, string fileName = "Generated.cs");

    ValidationResult Validate(
        string csharpCode,
        string fileName,
        IReadOnlyList<SourceFileInput>? companionSources);
}
