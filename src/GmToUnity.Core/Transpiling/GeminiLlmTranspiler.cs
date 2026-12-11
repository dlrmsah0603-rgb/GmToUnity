using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Transpiling;

/// <summary>
/// Gemini REST API transpiler using Structured Output (responseMimeType + responseSchema).
/// </summary>
public sealed class GeminiLlmTranspiler : ILlmTranspiler
{
    private readonly LlmProviderSettings _settings;
    private readonly HttpClient _httpClient;

    public GeminiLlmTranspiler(LlmProviderSettings settings, HttpClient? httpClient = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(10, settings.TimeoutSeconds))
        };
    }

    public string ProviderName => "Gemini";

    public async Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            return new TranspileResult(false, string.Empty, "Gemini API key is missing.");
        }

        var endpoint = BuildEndpointUrl();
        var systemPrompt = request.SystemPrompt ?? GmlPromptBuilder.BuildSystemPrompt();
        var userPrompt = request.UserPrompt ?? GmlPromptBuilder.BuildUserPrompt(request);

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            },
            generationConfig = new
            {
                temperature = _settings.Temperature,
                responseMimeType = "application/json",
                responseSchema = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        csharpCode = new { type = "STRING" },
                        requiredComponents = new
                        {
                            type = "ARRAY",
                            items = new { type = "STRING" }
                        },
                        notes = new
                        {
                            type = "ARRAY",
                            items = new { type = "STRING" }
                        }
                    },
                    required = new[] { "csharpCode" }
                }
            }
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        httpRequest.Headers.Add("x-goog-api-key", _settings.ApiKey);

        try
        {
            using var response = await _httpClient.SendAsync(httpRequest, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                return new TranspileResult(
                    false,
                    string.Empty,
                    $"Gemini API HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {Truncate(body, 400)}",
                    RawResponse: body);
            }

            var text = ExtractCandidateText(body);
            if (string.IsNullOrWhiteSpace(text))
            {
                return new TranspileResult(
                    false,
                    string.Empty,
                    "Gemini response did not contain candidate text.",
                    RawResponse: body);
            }

            if (!StructuredTranspileParser.TryParse(text, out var parsed, out var parseError) || parsed is null)
            {
                return new TranspileResult(false, string.Empty, parseError, RawResponse: text);
            }

            return new TranspileResult(
                true,
                parsed.CSharpCode,
                RequiredComponents: parsed.RequiredComponents,
                Notes: parsed.Notes,
                RawResponse: text);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new TranspileResult(false, string.Empty, $"Gemini request failed: {ex.Message}");
        }
    }

    private string BuildEndpointUrl()
    {
        var baseUrl = string.IsNullOrWhiteSpace(_settings.EndpointUrl)
            ? LlmProviderSettings.DefaultGeminiEndpoint
            : _settings.EndpointUrl.TrimEnd('/');

        if (baseUrl.EndsWith(":generateContent", StringComparison.OrdinalIgnoreCase))
        {
            return baseUrl;
        }

        var model = string.IsNullOrWhiteSpace(_settings.ModelName)
            ? LlmProviderSettings.DefaultGeminiModel
            : _settings.ModelName.Trim();

        if (model.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
        {
            model = model["models/".Length..];
        }

        return $"{baseUrl}/models/{model}:generateContent";
    }

    private static string? ExtractCandidateText(string responseJson)
    {
        var dto = JsonSerializer.Deserialize<GeminiResponseDto>(responseJson);
        return dto?.Candidates?
            .FirstOrDefault()?.Content?.Parts?
            .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text))?.Text;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "...";

    private sealed class GeminiResponseDto
    {
        [JsonPropertyName("candidates")]
        public List<GeminiCandidateDto>? Candidates { get; set; }
    }

    private sealed class GeminiCandidateDto
    {
        [JsonPropertyName("content")]
        public GeminiContentDto? Content { get; set; }
    }

    private sealed class GeminiContentDto
    {
        [JsonPropertyName("parts")]
        public List<GeminiPartDto>? Parts { get; set; }
    }

    private sealed class GeminiPartDto
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }
}
