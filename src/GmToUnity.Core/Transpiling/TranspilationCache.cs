using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GmToUnity.Core.Transpiling;

public sealed record TranspilationCacheEntry(
    string CacheKey,
    string ResourceName,
    string UnityClassName,
    string CSharpCode,
    IReadOnlyList<string> RequiredComponents,
    IReadOnlyList<string> Notes,
    DateTimeOffset CachedAtUtc);

/// <summary>
/// Abstraction for storing and retrieving Roslyn-verified C# transpilation results keyed by GML content hash.
/// </summary>
public interface ITranspilationCache
{
    bool TryGet(string cacheKey, out TranspilationCacheEntry? entry);
    void Set(string cacheKey, TranspilationCacheEntry entry);
}

/// <summary>
/// Computes deterministic SHA-256 cache keys from GML source content, resource structure, PPU, and prompt rules.
/// </summary>
public static class TranspilationCacheKeyBuilder
{
    private static readonly Lazy<string> SystemPromptHash = new(() =>
        ComputeSha256Hex(GmlPromptBuilder.BuildSystemPrompt()));

    public static string ComputeKey(TranspileRequest request, float pixelsPerUnit)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sb = new StringBuilder(1024);
        sb.Append("v1\n");
        sb.Append("prompt=").Append(SystemPromptHash.Value).Append('\n');
        sb.Append("kind=").Append(request.IsScript ? "script" : "object_or_room").Append('\n');
        sb.Append("resource=").Append(request.ResourceName).Append('\n');
        sb.Append("class=").Append(request.UnityClassName).Append('\n');
        sb.Append("parent=").Append(request.ParentClassName ?? string.Empty).Append('\n');
        sb.Append("ppu=").Append(pixelsPerUnit.ToString("R", CultureInfo.InvariantCulture)).Append('\n');

        foreach (var kv in request.EventsGml.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            sb.Append("event=").Append(kv.Key).Append('\n');
            sb.Append("len=").Append(kv.Value.Length).Append('\n');
            sb.Append(kv.Value).Append("\n---END-EVENT---\n");
        }

        return ComputeSha256Hex(sb.ToString());
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

/// <summary>
/// Thread-safe in-memory transpilation cache, useful for tests and ephemeral sessions.
/// </summary>
public sealed class InMemoryTranspilationCache : ITranspilationCache
{
    private readonly object _sync = new();
    private readonly Dictionary<string, TranspilationCacheEntry> _entries = new(StringComparer.Ordinal);

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _entries.Count;
            }
        }
    }

    public bool TryGet(string cacheKey, out TranspilationCacheEntry? entry)
    {
        lock (_sync)
        {
            return _entries.TryGetValue(cacheKey, out entry);
        }
    }

    public void Set(string cacheKey, TranspilationCacheEntry entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheKey);
        ArgumentNullException.ThrowIfNull(entry);

        lock (_sync)
        {
            _entries[cacheKey] = entry;
        }
    }
}

/// <summary>
/// JSON file-backed incremental transpilation cache that persists Roslyn-verified outputs across runs.
/// </summary>
public sealed class FileTranspilationCache : ITranspilationCache
{
    public const string DefaultCacheDirectoryName = ".gmtounity-cache";
    public const string DefaultCacheFileName = "transpile-cache.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly object _sync = new();
    private readonly string _cacheFilePath;
    private readonly Dictionary<string, TranspilationCacheEntry> _entries = new(StringComparer.Ordinal);

    public string CacheFilePath => _cacheFilePath;

    public FileTranspilationCache(string cacheFilePath)
    {
        if (string.IsNullOrWhiteSpace(cacheFilePath))
        {
            throw new ArgumentException("Cache file path cannot be empty.", nameof(cacheFilePath));
        }

        _cacheFilePath = Path.GetFullPath(cacheFilePath);
        LoadFromDisk();
    }

    public static string GetDefaultCachePath(string projectRootDir)
    {
        if (string.IsNullOrWhiteSpace(projectRootDir))
        {
            throw new ArgumentException("Project root directory cannot be empty.", nameof(projectRootDir));
        }

        return Path.Combine(Path.GetFullPath(projectRootDir), DefaultCacheDirectoryName, DefaultCacheFileName);
    }

    public static FileTranspilationCache CreateForProject(string projectRootDir) =>
        new(GetDefaultCachePath(projectRootDir));

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _entries.Count;
            }
        }
    }

    public bool TryGet(string cacheKey, out TranspilationCacheEntry? entry)
    {
        if (string.IsNullOrWhiteSpace(cacheKey))
        {
            entry = null;
            return false;
        }

        lock (_sync)
        {
            return _entries.TryGetValue(cacheKey, out entry);
        }
    }

    public void Set(string cacheKey, TranspilationCacheEntry entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheKey);
        ArgumentNullException.ThrowIfNull(entry);

        lock (_sync)
        {
            _entries[cacheKey] = entry;
            SaveToDiskLocked();
        }
    }

    private void LoadFromDisk()
    {
        if (!File.Exists(_cacheFilePath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_cacheFilePath);
            var doc = JsonSerializer.Deserialize<CacheDocument>(json, JsonOptions);
            if (doc?.Entries is null)
            {
                return;
            }

            foreach (var item in doc.Entries)
            {
                if (!string.IsNullOrWhiteSpace(item.CacheKey) && !string.IsNullOrWhiteSpace(item.CSharpCode))
                {
                    _entries[item.CacheKey] = item;
                }
            }
        }
        catch
        {
            // Ignore malformed or unreadable cache files and rebuild cleanly.
            _entries.Clear();
        }
    }

    private void SaveToDiskLocked()
    {
        var dir = Path.GetDirectoryName(_cacheFilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var doc = new CacheDocument
        {
            Version = 1,
            Entries = _entries.Values.OrderBy(e => e.ResourceName, StringComparer.OrdinalIgnoreCase).ToList()
        };

        var json = JsonSerializer.Serialize(doc, JsonOptions);
        var tempPath = $"{_cacheFilePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _cacheFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* best-effort cleanup */ }
            }
        }
    }

    private sealed class CacheDocument
    {
        public int Version { get; set; } = 1;
        public List<TranspilationCacheEntry> Entries { get; set; } = [];
    }
}
