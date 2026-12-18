namespace GmToUnity.Core.Transpiling;

public enum LlmProviderKind
{
    Gemini,
    OpenAiCompatible,
    Mock
}

public sealed class LlmProviderSettings
{
    public const string DefaultGeminiEndpoint = "https://generativelanguage.googleapis.com/v1beta";
    public const string DefaultGeminiModel = "gemini-2.5-flash";
    public const string DefaultOpenAiEndpoint = "http://localhost:11434/v1/chat/completions";
    public const string DefaultOpenAiModel = "qwen2.5-coder:14b";
    public const string DefaultMockModel = "mock-dry-run";

    public LlmProviderKind Provider { get; set; } = LlmProviderKind.Gemini;
    public string ApiKey { get; set; } = string.Empty;
    public string EndpointUrl { get; set; } = DefaultGeminiEndpoint;
    public string ModelName { get; set; } = DefaultGeminiModel;
    public float Temperature { get; set; } = 0.1f;
    public int MaxRepairAttempts { get; set; } = 3;
    public int TimeoutSeconds { get; set; } = 120;

    public static LlmProviderSettings CreateGeminiDefault(
        string apiKey = "",
        string model = DefaultGeminiModel) => new()
    {
        Provider = LlmProviderKind.Gemini,
        ApiKey = apiKey,
        EndpointUrl = DefaultGeminiEndpoint,
        ModelName = model
    };

    public static LlmProviderSettings CreateOllamaDefault(
        string model = DefaultOpenAiModel,
        string endpoint = DefaultOpenAiEndpoint,
        string apiKey = "") => new()
    {
        Provider = LlmProviderKind.OpenAiCompatible,
        ApiKey = apiKey,
        EndpointUrl = endpoint,
        ModelName = model
    };

    public static LlmProviderSettings CreateMockDefault() => new()
    {
        Provider = LlmProviderKind.Mock,
        EndpointUrl = "mock://local",
        ModelName = DefaultMockModel,
        MaxRepairAttempts = 1
    };
}
