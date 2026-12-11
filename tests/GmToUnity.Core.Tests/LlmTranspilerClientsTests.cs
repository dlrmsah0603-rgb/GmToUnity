using System.Net;
using System.Text;
using System.Text.Json;
using GmToUnity.Core.Transpiling;

namespace GmToUnity.Core.Tests;

public class LlmTranspilerClientsTests
{
    [Fact]
    public async Task GeminiLlmTranspiler_SendsExpectedRequestAndParsesStructuredOutput()
    {
        string? capturedUri = null;
        string? capturedApiKey = null;
        string? capturedBody = null;

        var responseJson = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      {
                        "text": "{\"csharpCode\":\"namespace GmToUnity.Generated { public class ObjTest : GmToUnity.Runtime.GmBehaviour {} }\",\"requiredComponents\":[\"SpriteRenderer\"],\"notes\":[\"ok\"]}"
                      }
                    ]
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(async (req, _) =>
        {
            capturedUri = req.RequestUri?.ToString();
            capturedApiKey = req.Headers.TryGetValues("x-goog-api-key", out var vals) ? vals.FirstOrDefault() : null;
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        });

        var settings = LlmProviderSettings.CreateGeminiDefault("test-gemini-key", "gemini-2.5-flash");
        var client = new GeminiLlmTranspiler(settings, new HttpClient(handler));

        var result = await client.TranspileAsync(new TranspileRequest(
            "obj_test",
            "ObjTest",
            null,
            new Dictionary<string, string> { ["Create"] = "hp = 10;" }));

        Assert.True(result.Success);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent", capturedUri);
        Assert.Equal("test-gemini-key", capturedApiKey);
        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody);
        Assert.Equal("application/json", doc.RootElement.GetProperty("generationConfig").GetProperty("responseMimeType").GetString());
        Assert.True(doc.RootElement.GetProperty("generationConfig").TryGetProperty("responseSchema", out _));
        Assert.Contains("ObjTest", result.CSharpCode);
        Assert.Equal(["SpriteRenderer"], result.RequiredComponents);
    }

    [Fact]
    public async Task GeminiLlmTranspiler_HttpError_ReturnsFailureResultWithoutThrowing()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("{\"error\":\"invalid key\"}", Encoding.UTF8, "application/json")
        }));

        var client = new GeminiLlmTranspiler(
            LlmProviderSettings.CreateGeminiDefault("bad-key"),
            new HttpClient(handler));

        var result = await client.TranspileAsync(new TranspileRequest("obj_test", "ObjTest", null, new Dictionary<string, string>()));

        Assert.False(result.Success);
        Assert.Contains("401", result.ErrorMessage);
    }

    [Fact]
    public async Task OpenAiCompatibleLlmTranspiler_SendsBearerAndJsonFormat_AndParsesChoice()
    {
        string? capturedUri = null;
        string? capturedAuth = null;
        string? capturedBody = null;

        var responseJson = """
            {
              "choices": [
                {
                  "message": {
                    "content": "{\"csharpCode\":\"namespace GmToUnity.Generated { public class ObjLocal : GmToUnity.Runtime.GmBehaviour {} }\",\"requiredComponents\":[],\"notes\":[\"local\"]}"
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(async (req, _) =>
        {
            capturedUri = req.RequestUri?.ToString();
            capturedAuth = req.Headers.Authorization?.ToString();
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        });

        var settings = LlmProviderSettings.CreateOllamaDefault("qwen2.5-coder:14b", "http://localhost:11434/v1/chat/completions", "local-token");
        var client = new OpenAiCompatibleLlmTranspiler(settings, new HttpClient(handler));

        var result = await client.TranspileAsync(new TranspileRequest(
            "obj_local",
            "ObjLocal",
            null,
            new Dictionary<string, string> { ["Step"] = "x += 1;" }));

        Assert.True(result.Success);
        Assert.Equal("http://localhost:11434/v1/chat/completions", capturedUri);
        Assert.Equal("Bearer local-token", capturedAuth);
        using var doc = JsonDocument.Parse(capturedBody!);
        Assert.Equal("qwen2.5-coder:14b", doc.RootElement.GetProperty("model").GetString());
        Assert.Equal("json_object", doc.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Contains("ObjLocal", result.CSharpCode);
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }
}
