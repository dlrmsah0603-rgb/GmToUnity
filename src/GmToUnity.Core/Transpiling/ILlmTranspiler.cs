namespace GmToUnity.Core.Transpiling;

public sealed record TranspileRequest(
    string ResourceName,
    string UnityClassName,
    string? ParentClassName,
    IReadOnlyDictionary<string, string> EventsGml,
    string? ContextSummary = null,
    string? SystemPrompt = null,
    string? UserPrompt = null,
    bool IsScript = false,
    bool IsShader = false);

public sealed record TranspileResult(
    bool Success,
    string CSharpCode,
    string? ErrorMessage = null,
    IReadOnlyList<string>? RequiredComponents = null,
    IReadOnlyList<string>? Notes = null,
    string? RawResponse = null);

/// <summary>
/// Abstraction for LLM backends (Gemini API, OpenAI-compatible local Ollama/vLLM, etc.).
/// </summary>
public interface ILlmTranspiler
{
    string ProviderName { get; }
    Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default);
}
