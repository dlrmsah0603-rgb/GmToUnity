using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GmToUnity.Core.Transpiling;

public sealed record StructuredTranspilePayload(
    string CSharpCode,
    IReadOnlyList<string> RequiredComponents,
    IReadOnlyList<string> Notes);

/// <summary>
/// Extracts structured C# output from LLM responses, handling pure JSON, fenced ```json blocks,
/// and raw ```csharp blocks as a resilient fallback for local LLMs.
/// </summary>
public static partial class StructuredTranspileParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true
    };

    public static bool TryParse(
        string rawResponse,
        out StructuredTranspilePayload? payload,
        out string? errorMessage)
    {
        payload = null;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(rawResponse))
        {
            errorMessage = "LLM returned an empty response.";
            return false;
        }

        var trimmed = rawResponse.Trim();

        // 1. Try direct JSON or JSON inside ```json ... ``` fence
        var jsonCandidate = TryExtractJsonBlock(trimmed);
        if (jsonCandidate is not null && TryDeserializePayload(jsonCandidate, out payload))
        {
            return true;
        }

        // 2. Fallback: extract ```csharp / ```cs / ```shaderlab / ```hlsl / ```shader code block if model skipped JSON wrapper
        var codeFenceMatch = CodeFenceRegex().Match(trimmed);
        if (codeFenceMatch.Success)
        {
            var code = codeFenceMatch.Groups["code"].Value.Trim();
            if (!string.IsNullOrWhiteSpace(code))
            {
                payload = new StructuredTranspilePayload(
                    FormatCSharpIfSingleLine(code),
                    [],
                    ["Parsed from markdown code fence fallback."]);
                return true;
            }
        }

        // 3. Fallback: if response already looks like raw C# or Unity ShaderLab source
        if (trimmed.Contains("namespace ", StringComparison.Ordinal) ||
            trimmed.Contains("class ", StringComparison.Ordinal) ||
            trimmed.Contains("Shader \"", StringComparison.Ordinal))
        {
            payload = new StructuredTranspilePayload(
                FormatCSharpIfSingleLine(trimmed),
                [],
                ["Parsed from raw source text fallback."]);
            return true;
        }

        errorMessage = "Could not extract structured JSON or C# code from LLM response.";
        return false;
    }

    private static string? TryExtractJsonBlock(string text)
    {
        var fenceMatch = JsonFenceRegex().Match(text);
        if (fenceMatch.Success)
        {
            return fenceMatch.Groups["json"].Value.Trim();
        }

        var firstBrace = text.IndexOf('{');
        var lastBrace = text.LastIndexOf('}');
        if (firstBrace >= 0 && lastBrace > firstBrace)
        {
            return text[firstBrace..(lastBrace + 1)];
        }

        return null;
    }

    private static bool TryDeserializePayload(string json, out StructuredTranspilePayload? payload)
    {
        payload = null;
        try
        {
            var dto = JsonSerializer.Deserialize<StructuredResponseDto>(json, JsonOptions);
            var resolvedCode = !string.IsNullOrWhiteSpace(dto?.CSharpCode) ? dto!.CSharpCode : dto?.ShaderCode;
            if (dto is null || string.IsNullOrWhiteSpace(resolvedCode))
            {
                return false;
            }

            payload = new StructuredTranspilePayload(
                FormatCSharpIfSingleLine(resolvedCode.Trim()),
                dto.RequiredComponents ?? [],
                dto.Notes ?? []);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Formats C# source using Roslyn when an LLM returns collapsed single-line code.
    /// Leaves shaders and multi-line code untouched.
    /// </summary>
    public static string FormatCSharpIfSingleLine(string code)
    {
        if (string.IsNullOrWhiteSpace(code) ||
            code.Contains("Shader \"", StringComparison.Ordinal))
        {
            return code;
        }

        var lineCount = 1;
        for (var i = 0; i < code.Length; i++)
        {
            if (code[i] == '\n')
            {
                lineCount++;
                if (lineCount > 2)
                {
                    return code;
                }
            }
        }

        if (code.Length < 80 || (!code.Contains(';') && !code.Contains('{')))
        {
            return code;
        }

        try
        {
            var tree = CSharpSyntaxTree.ParseText(code);
            if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                return code;
            }

            var formatted = tree.GetRoot().NormalizeWhitespace().ToFullString().Trim();
            return string.IsNullOrWhiteSpace(formatted) ? code : formatted;
        }
        catch
        {
            return code;
        }
    }

    private sealed class StructuredResponseDto
    {
        [JsonPropertyName("csharpCode")]
        public string? CSharpCode { get; set; }

        [JsonPropertyName("shaderCode")]
        public string? ShaderCode { get; set; }

        [JsonPropertyName("requiredComponents")]
        public List<string>? RequiredComponents { get; set; }

        [JsonPropertyName("notes")]
        public List<string>? Notes { get; set; }
    }

    [GeneratedRegex(@"```(?:json)?\s*(?<json>\{[\s\S]*?\})\s*```", RegexOptions.IgnoreCase)]
    private static partial Regex JsonFenceRegex();

    [GeneratedRegex(@"```(?:csharp|cs|shaderlab|hlsl|shader|glsl)\s*(?<code>[\s\S]*?)\s*```", RegexOptions.IgnoreCase)]
    private static partial Regex CodeFenceRegex();
}
