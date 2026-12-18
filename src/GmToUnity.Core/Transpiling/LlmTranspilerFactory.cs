namespace GmToUnity.Core.Transpiling;

public static class LlmTranspilerFactory
{
    public static ILlmTranspiler Create(LlmProviderSettings settings, HttpClient? httpClient = null) =>
        settings.Provider switch
        {
            LlmProviderKind.Gemini => new GeminiLlmTranspiler(settings, httpClient),
            LlmProviderKind.OpenAiCompatible => new OpenAiCompatibleLlmTranspiler(settings, httpClient),
            LlmProviderKind.Mock => new MockLlmTranspiler(),
            _ => throw new ArgumentOutOfRangeException(nameof(settings), $"Unsupported LLM provider: {settings.Provider}")
        };
}
