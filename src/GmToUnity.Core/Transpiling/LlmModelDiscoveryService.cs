using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Transpiling;

public sealed record ModelDiscoveryResult(
    bool Success,
    IReadOnlyList<string> Models,
    string? ErrorMessage = null);

/// <summary>
/// Fetches available model identifiers directly from Gemini or OpenAI-compatible endpoints.
/// </summary>
public sealed class LlmModelDiscoveryService
{
    private readonly HttpClient _httpClient;

    public LlmModelDiscoveryService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public async Task<ModelDiscoveryResult> ListModelsAsync(
        LlmProviderSettings settings,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.Provider switch
        {
            LlmProviderKind.Mock => new ModelDiscoveryResult(true, [LlmProviderSettings.DefaultMockModel]),
            LlmProviderKind.Gemini => await ListGeminiModelsAsync(settings, ct),
            LlmProviderKind.OpenAiCompatible => await ListOpenAiCompatibleModelsAsync(settings, ct),
            _ => new ModelDiscoveryResult(false, [], $"Unsupported provider: {settings.Provider}")
        };
    }

    private async Task<ModelDiscoveryResult> ListGeminiModelsAsync(
        LlmProviderSettings settings,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return new ModelDiscoveryResult(false, [], "Gemini API key is required to list models.");
        }

        var url = BuildGeminiModelsUrl(settings.EndpointUrl);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("x-goog-api-key", settings.ApiKey.Trim());

        try
        {
            using var response = await _httpClient.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                return new ModelDiscoveryResult(
                    false,
                    [],
                    $"Gemini HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {Truncate(body, 300)}");
            }

            var dto = JsonSerializer.Deserialize<GeminiModelsResponseDto>(body);
            var models = dto?.Models?
                .Where(m => !string.IsNullOrWhiteSpace(m.Name))
                .Where(m => m.SupportedGenerationMethods is null ||
                            m.SupportedGenerationMethods.Contains("generateContent", StringComparer.OrdinalIgnoreCase))
                .Select(m => StripModelsPrefix(m.Name!))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];

            return new ModelDiscoveryResult(true, models);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new ModelDiscoveryResult(false, [], $"Failed to fetch Gemini models: {ex.Message}");
        }
    }

    private async Task<ModelDiscoveryResult> ListOpenAiCompatibleModelsAsync(
        LlmProviderSettings settings,
        CancellationToken ct)
    {
        var url = BuildOpenAiModelsUrl(settings.EndpointUrl);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        }

        try
        {
            using var response = await _httpClient.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                return new ModelDiscoveryResult(
                    false,
                    [],
                    $"Endpoint HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {Truncate(body, 300)}");
            }

            var dto = JsonSerializer.Deserialize<OpenAiModelsResponseDto>(body);
            var models = dto?.Data?
                .Where(m => !string.IsNullOrWhiteSpace(m.Id))
                .Select(m => m.Id!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];

            return new ModelDiscoveryResult(true, models);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new ModelDiscoveryResult(false, [], $"Failed to fetch models: {ex.Message}");
        }
    }

    internal static string BuildGeminiModelsUrl(string? endpointUrl)
    {
        var baseUrl = string.IsNullOrWhiteSpace(endpointUrl)
            ? LlmProviderSettings.DefaultGeminiEndpoint
            : endpointUrl.Trim().TrimEnd('/');

        var modelsIdx = baseUrl.IndexOf("/models/", StringComparison.OrdinalIgnoreCase);
        if (modelsIdx >= 0)
        {
            baseUrl = baseUrl[..modelsIdx];
        }

        if (baseUrl.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
        {
            return baseUrl;
        }

        return $"{baseUrl}/models";
    }

    internal static string BuildOpenAiModelsUrl(string? endpointUrl)
    {
        var baseUrl = string.IsNullOrWhiteSpace(endpointUrl)
            ? LlmProviderSettings.DefaultOpenAiEndpoint
            : endpointUrl.Trim().TrimEnd('/');

        var chatIdx = baseUrl.IndexOf("/chat/completions", StringComparison.OrdinalIgnoreCase);
        if (chatIdx >= 0)
        {
            baseUrl = baseUrl[..chatIdx];
        }

        if (baseUrl.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
        {
            return baseUrl;
        }

        if (baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            return $"{baseUrl}/models";
        }

        return $"{baseUrl}/v1/models";
    }

    private static string StripModelsPrefix(string name)
    {
        var trimmed = name.Trim();
        return trimmed.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
            ? trimmed["models/".Length..]
            : trimmed;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "...";

    private sealed class GeminiModelsResponseDto
    {
        [JsonPropertyName("models")]
        public List<GeminiModelItemDto>? Models { get; set; }
    }

    private sealed class GeminiModelItemDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("supportedGenerationMethods")]
        public List<string>? SupportedGenerationMethods { get; set; }
    }

    private sealed class OpenAiModelsResponseDto
    {
        [JsonPropertyName("data")]
        public List<OpenAiModelItemDto>? Data { get; set; }
    }

    private sealed class OpenAiModelItemDto
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }
    }
}
