using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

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

        // 2. Fallback: extract ```csharp / ```cs / ``` code block if model skipped JSON wrapper
        var codeFenceMatch = CSharpFenceRegex().Match(trimmed);
        if (codeFenceMatch.Success)
        {
            var code = codeFenceMatch.Groups["code"].Value.Trim();
            if (!string.IsNullOrWhiteSpace(code))
            {
                payload = new StructuredTranspilePayload(code, [], ["Parsed from markdown C# code fence fallback."]);
                return true;
            }
        }

        // 3. Fallback: if response already looks like raw C# source
        if (trimmed.Contains("namespace ", StringComparison.Ordinal) ||
            trimmed.Contains("class ", StringComparison.Ordinal))
        {
            payload = new StructuredTranspilePayload(trimmed, [], ["Parsed from raw C# text fallback."]);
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
            if (dto is null || string.IsNullOrWhiteSpace(dto.CSharpCode))
            {
                return false;
            }

            payload = new StructuredTranspilePayload(
                dto.CSharpCode.Trim(),
                dto.RequiredComponents ?? [],
                dto.Notes ?? []);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed class StructuredResponseDto
    {
        [JsonPropertyName("csharpCode")]
        public string? CSharpCode { get; set; }

        [JsonPropertyName("requiredComponents")]
        public List<string>? RequiredComponents { get; set; }

        [JsonPropertyName("notes")]
        public List<string>? Notes { get; set; }
    }

    [GeneratedRegex(@"```(?:json)?\s*(?<json>\{[\s\S]*?\})\s*```", RegexOptions.IgnoreCase)]
    private static partial Regex JsonFenceRegex();

    [GeneratedRegex(@"```(?:csharp|cs)\s*(?<code>[\s\S]*?)\s*```", RegexOptions.IgnoreCase)]
    private static partial Regex CSharpFenceRegex();
}
