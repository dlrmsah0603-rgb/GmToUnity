using GmToUnity.Core.Transpiling;

namespace GmToUnity.Core.Tests;

public class StructuredTranspileParserTests
{
    [Fact]
    public void TryParse_ValidJson_ExtractsCodeComponentsAndNotes()
    {
        const string json = """
            {
              "csharpCode": "namespace GmToUnity.Generated { public class Test {} }",
              "requiredComponents": ["SpriteRenderer", "BoxCollider2D"],
              "notes": ["Converted alarm 0"]
            }
            """;

        var ok = StructuredTranspileParser.TryParse(json, out var payload, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(payload);
        Assert.Contains("public class Test", payload.CSharpCode);
        Assert.Equal(["SpriteRenderer", "BoxCollider2D"], payload.RequiredComponents);
        Assert.Equal(["Converted alarm 0"], payload.Notes);
    }

    [Fact]
    public void TryParse_FencedJson_ExtractsPayload()
    {
        const string text = """
            Here is the converted output:
            ```json
            {
              "csharpCode": "public class Foo {}",
              "requiredComponents": [],
              "notes": []
            }
            ```
            """;

        var ok = StructuredTranspileParser.TryParse(text, out var payload, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal("public class Foo {}", payload!.CSharpCode);
    }

    [Fact]
    public void TryParse_CSharpFenceFallback_ExtractsCode()
    {
        const string text = """
            ```csharp
            namespace GmToUnity.Generated
            {
                public class FallbackObj {}
            }
            ```
            """;

        var ok = StructuredTranspileParser.TryParse(text, out var payload, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Contains("FallbackObj", payload!.CSharpCode);
    }

    [Fact]
    public void TryParse_EmptyOrNonCodeText_ReturnsFalse()
    {
        Assert.False(StructuredTranspileParser.TryParse("", out _, out _));
        Assert.False(StructuredTranspileParser.TryParse("Sorry, I cannot help with that.", out _, out _));
    }
}
