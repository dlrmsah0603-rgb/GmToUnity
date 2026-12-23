using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class TranspilationCacheTests
{
    private const string ValidHeroCode = """
        using GmToUnity.Runtime;
        namespace GmToUnity.Generated
        {
            public class ObjHero : GmBehaviour
            {
                private int _hp = 100;
                protected override void OnStep()
                {
                    _hp += 1;
                }
            }
        }
        """;

    [Fact]
    public async Task Pipeline_ReusesRoslynVerifiedCache_WhenGmlIsUnchanged()
    {
        var llmCalls = 0;
        var fakeLlm = new CountingFakeTranspiler(_ =>
        {
            llmCalls++;
            return new TranspileResult(true, ValidHeroCode, RequiredComponents: ["SpriteRenderer"], Notes: ["cached-note"]);
        });

        var cache = new InMemoryTranspilationCache();
        var pipeline = new SelfHealingTranspilationPipeline(fakeLlm, new RoslynCSharpValidator(), cache);

        var project = new ProjectIr { Options = new ConversionOptions { PixelsPerUnit = 32f } };
        var obj = CreateHeroObject("hp = 100;");

        var first = await pipeline.TranspileObjectAsync(obj, project, maxRepairAttempts: 1);
        Assert.True(first.Success);
        Assert.False(first.FromCache);
        Assert.Equal(1, llmCalls);
        Assert.Equal(1, cache.Count);

        // Second run with identical GML must hit cache and skip LLM
        obj.GeneratedCSharpCode = null;
        var second = await pipeline.TranspileObjectAsync(obj, project, maxRepairAttempts: 1);
        Assert.True(second.Success);
        Assert.True(second.FromCache);
        Assert.Empty(second.Attempts);
        Assert.Equal(1, llmCalls);
        Assert.Equal(ValidHeroCode, obj.GeneratedCSharpCode);
        Assert.Equal(["SpriteRenderer"], second.RequiredComponents);
    }

    [Fact]
    public async Task Pipeline_InvalidatesCache_WhenGmlOrPpuChanges()
    {
        var llmCalls = 0;
        var fakeLlm = new CountingFakeTranspiler(_ =>
        {
            llmCalls++;
            return new TranspileResult(true, ValidHeroCode);
        });

        var cache = new InMemoryTranspilationCache();
        var pipeline = new SelfHealingTranspilationPipeline(fakeLlm, new RoslynCSharpValidator(), cache);

        var project = new ProjectIr { Options = new ConversionOptions { PixelsPerUnit = 32f } };
        var obj = CreateHeroObject("hp = 100;");

        var first = await pipeline.TranspileObjectAsync(obj, project, maxRepairAttempts: 1);
        Assert.False(first.FromCache);
        Assert.Equal(1, llmCalls);

        // Change GML -> cache miss
        obj.Events[0].GmlCode = "hp = 200;";
        var second = await pipeline.TranspileObjectAsync(obj, project, maxRepairAttempts: 1);
        Assert.False(second.FromCache);
        Assert.Equal(2, llmCalls);

        // Change PPU -> cache miss
        project.Options.PixelsPerUnit = 64f;
        var third = await pipeline.TranspileObjectAsync(obj, project, maxRepairAttempts: 1);
        Assert.False(third.FromCache);
        Assert.Equal(3, llmCalls);
    }

    [Fact]
    public async Task Pipeline_TreatsCorruptOrIncompatibleCachedCodeAsMiss_AndReTranspiles()
    {
        var llmCalls = 0;
        var fakeLlm = new CountingFakeTranspiler(_ =>
        {
            llmCalls++;
            return new TranspileResult(true, ValidHeroCode);
        });

        var cache = new InMemoryTranspilationCache();
        var project = new ProjectIr { Options = new ConversionOptions { PixelsPerUnit = 32f } };
        var obj = CreateHeroObject("hp = 100;");

        var request = new TranspileRequest(
            obj.Name,
            obj.UnityClassName,
            null,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Step (Step_0.gml)"] = "hp = 100;"
            },
            IsScript: false);
        var key = TranspilationCacheKeyBuilder.ComputeKey(request, project.Options.PixelsPerUnit);

        // Pre-seed cache with uncompilable C# code
        cache.Set(key, new TranspilationCacheEntry(
            key,
            obj.Name,
            obj.UnityClassName,
            "namespace GmToUnity.Generated { public class ObjHero { void Broken() { missing_symbol = 1; } } }",
            [],
            [],
            DateTimeOffset.UtcNow));

        var pipeline = new SelfHealingTranspilationPipeline(fakeLlm, new RoslynCSharpValidator(), cache);
        var result = await pipeline.TranspileObjectAsync(obj, project, maxRepairAttempts: 1);

        Assert.True(result.Success);
        Assert.False(result.FromCache);
        Assert.Equal(1, llmCalls);
        Assert.Equal(ValidHeroCode, obj.GeneratedCSharpCode);
    }

    [Fact]
    public void FileTranspilationCache_PersistsAndReloadsEntries_AndHandlesCorruptJson()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnityCacheTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            var cachePath = FileTranspilationCache.GetDefaultCachePath(tempDir);
            var writerCache = new FileTranspilationCache(cachePath);
            var entry = new TranspilationCacheEntry(
                "abc123",
                "obj_hero",
                "ObjHero",
                ValidHeroCode,
                ["Rigidbody2D"],
                ["ok"],
                DateTimeOffset.UtcNow);

            writerCache.Set("abc123", entry);
            Assert.True(File.Exists(cachePath));

            var readerCache = new FileTranspilationCache(cachePath);
            Assert.True(readerCache.TryGet("abc123", out var loaded));
            Assert.NotNull(loaded);
            Assert.Equal(ValidHeroCode, loaded!.CSharpCode);
            Assert.Equal(["Rigidbody2D"], loaded.RequiredComponents);

            // Corrupt the cache file and verify graceful recovery
            File.WriteAllText(cachePath, "{ not valid json");
            var recoveredCache = new FileTranspilationCache(cachePath);
            Assert.Equal(0, recoveredCache.Count);
            Assert.False(recoveredCache.TryGet("abc123", out _));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static ObjectIr CreateHeroObject(string gml) => new()
    {
        Name = "obj_hero",
        UnityClassName = "ObjHero",
        Events =
        [
            new ObjectEventIr
            {
                DisplayName = "Step",
                GmlFileName = "Step_0.gml",
                GmlCode = gml
            }
        ]
    };

    private sealed class CountingFakeTranspiler(Func<TranspileRequest, TranspileResult> responder) : ILlmTranspiler
    {
        public string ProviderName => "FakeCacheTestLlm";

        public Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default) =>
            Task.FromResult(responder(request));
    }
}
