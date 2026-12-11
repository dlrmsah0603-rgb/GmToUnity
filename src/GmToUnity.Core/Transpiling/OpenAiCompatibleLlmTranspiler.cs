using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Transpiling;

/// <summary>
/// OpenAI-compatible Chat Completions transpiler supporting local Ollama, vLLM, LM Studio, and OpenAI endpoints.
/// </summary>
public sealed class OpenAiCompatibleLlmTranspiler : ILlmTranspiler
{
    private readonly LlmProviderSettings _settings;
    private readonly HttpClient _httpClient;

    public OpenAiCompatibleLlmTranspiler(LlmProviderSettings settings, HttpClient? httpClient = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(10, settings.TimeoutSeconds))
        };
    }

    public string ProviderName => "OpenAI-Compatible";

    public async Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default)
    {
        var endpoint = BuildEndpointUrl();
        var systemPrompt = request.SystemPrompt ?? GmlPromptBuilder.BuildSystemPrompt();
        var userPrompt = request.UserPrompt ?? GmlPromptBuilder.BuildUserPrompt(request);
        var model = string.IsNullOrWhiteSpace(_settings.ModelName)
            ? LlmProviderSettings.DefaultOpenAiModel
            : _settings.ModelName.Trim();

        var payload = new
        {
            model,
            temperature = _settings.Temperature,
            response_format = new { type = "json_object" },
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (!string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        }

        try
        {
            using var response = await _httpClient.SendAsync(httpRequest, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                return new TranspileResult(
                    false,
                    string.Empty,
                    $"OpenAI-compatible API HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {Truncate(body, 400)}",
                    RawResponse: body);
            }

            var content = ExtractChoiceContent(body);
            if (string.IsNullOrWhiteSpace(content))
            {
                return new TranspileResult(
                    false,
                    string.Empty,
                    "OpenAI-compatible response did not contain message content.",
                    RawResponse: body);
            }

            if (!StructuredTranspileParser.TryParse(content, out var parsed, out var parseError) || parsed is null)
            {
                return new TranspileResult(false, string.Empty, parseError, RawResponse: content);
            }

            return new TranspileResult(
                true,
                parsed.CSharpCode,
                RequiredComponents: parsed.RequiredComponents,
                Notes: parsed.Notes,
                RawResponse: content);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new TranspileResult(false, string.Empty, $"OpenAI-compatible request failed: {ex.Message}");
        }
    }

    private string BuildEndpointUrl()
    {
        var url = string.IsNullOrWhiteSpace(_settings.EndpointUrl)
            ? LlmProviderSettings.DefaultOpenAiEndpoint
            : _settings.EndpointUrl.TrimEnd('/');

        if (url.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        if (url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            return $"{url}/chat/completions";
        }

        return $"{url}/v1/chat/completions";
    }

    private static string? ExtractChoiceContent(string responseJson)
    {
        var dto = JsonSerializer.Deserialize<ChatCompletionResponseDto>(responseJson);
        return dto?.Choices?.FirstOrDefault()?.Message?.Content;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "...";

    private sealed class ChatCompletionResponseDto
    {
        [JsonPropertyName("choices")]
        public List<ChatChoiceDto>? Choices { get; set; }
    }

    private sealed class ChatChoiceDto
    {
        [JsonPropertyName("message")]
        public ChatMessageDto? Message { get; set; }
    }

    private sealed class ChatMessageDto
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
}
