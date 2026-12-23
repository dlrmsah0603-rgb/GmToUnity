using System.Text.Json;

namespace GmToUnity.Core.Settings;

/// <summary>
/// Persisted non-secret user preferences for the GmToUnity Desktop application.
/// API keys are intentionally excluded and resolved from environment variables or per-session input.
/// </summary>
public sealed class UserSettings
{
    public string LastYypPath { get; set; } = string.Empty;
    public int SelectedProviderIndex { get; set; }
    public string ApiEndpoint { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public float PixelsPerUnit { get; set; } = 32f;
    public int MaxRepairAttempts { get; set; } = 3;
    public string UnityManagedDllDir { get; set; } = string.Empty;
}

/// <summary>
/// Loads and atomically saves UserSettings as JSON in the user's local application settings folder.
/// </summary>
public sealed class UserSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public string SettingsFilePath { get; }

    public UserSettingsStore(string? settingsFilePath = null)
    {
        SettingsFilePath = string.IsNullOrWhiteSpace(settingsFilePath)
            ? GetDefaultSettingsPath()
            : Path.GetFullPath(settingsFilePath);
    }

    public static string GetDefaultSettingsPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Path.GetTempPath();
        }

        return Path.Combine(appData, "GmToUnity", "desktop_settings.json");
    }

    public UserSettings Load()
    {
        if (!File.Exists(SettingsFilePath))
        {
            return new UserSettings();
        }

        try
        {
            var json = File.ReadAllText(SettingsFilePath);
            var loaded = JsonSerializer.Deserialize<UserSettings>(json, JsonOptions);
            return Normalize(loaded ?? new UserSettings());
        }
        catch
        {
            return new UserSettings();
        }
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = Normalize(settings);

        var dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        var tempPath = $"{SettingsFilePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort temp cleanup.
                }
            }
        }
    }

    private static UserSettings Normalize(UserSettings settings)
    {
        return new UserSettings
        {
            LastYypPath = settings.LastYypPath?.Trim() ?? string.Empty,
            SelectedProviderIndex = Math.Clamp(settings.SelectedProviderIndex, 0, 2),
            ApiEndpoint = settings.ApiEndpoint?.Trim() ?? string.Empty,
            ModelName = settings.ModelName?.Trim() ?? string.Empty,
            PixelsPerUnit = settings.PixelsPerUnit > 0f && float.IsFinite(settings.PixelsPerUnit)
                ? settings.PixelsPerUnit
                : 32f,
            MaxRepairAttempts = Math.Clamp(settings.MaxRepairAttempts, 0, 20),
            UnityManagedDllDir = settings.UnityManagedDllDir?.Trim() ?? string.Empty
        };
    }
}
