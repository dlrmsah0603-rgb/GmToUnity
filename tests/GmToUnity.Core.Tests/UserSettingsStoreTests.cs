using GmToUnity.Core.Settings;

namespace GmToUnity.Core.Tests;

public class UserSettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsAllPersistedDesktopFields_WithoutPersistingApiKey()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnitySettingsTest_" + Guid.NewGuid().ToString("N"));
        var settingsPath = Path.Combine(tempDir, "desktop_settings.json");

        try
        {
            var store = new UserSettingsStore(settingsPath);
            var original = new UserSettings
            {
                LastYypPath = @"C:\Games\MyGmsProject\MyGmsProject.yyp",
                SelectedProviderIndex = 1,
                ApiEndpoint = "http://localhost:11434/v1/chat/completions",
                ModelName = "qwen2.5-coder:14b",
                PixelsPerUnit = 16f,
                MaxRepairAttempts = 5,
                UnityManagedDllDir = @"C:\Unity\Editor\Data\Managed"
            };

            store.Save(original);
            Assert.True(File.Exists(settingsPath));

            var rawJson = File.ReadAllText(settingsPath);
            Assert.DoesNotContain("apiKey", rawJson, StringComparison.OrdinalIgnoreCase);

            var loaded = store.Load();
            Assert.Equal(original.LastYypPath, loaded.LastYypPath);
            Assert.Equal(1, loaded.SelectedProviderIndex);
            Assert.Equal(original.ApiEndpoint, loaded.ApiEndpoint);
            Assert.Equal(original.ModelName, loaded.ModelName);
            Assert.Equal(16f, loaded.PixelsPerUnit);
            Assert.Equal(5, loaded.MaxRepairAttempts);
            Assert.Equal(original.UnityManagedDllDir, loaded.UnityManagedDllDir);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_WhenMissingOrCorruptedOrOutOfRange_ReturnsNormalizedDefaults()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnitySettingsFallback_" + Guid.NewGuid().ToString("N"));
        var settingsPath = Path.Combine(tempDir, "desktop_settings.json");

        try
        {
            var store = new UserSettingsStore(settingsPath);

            // Missing file -> defaults
            var missingDefaults = store.Load();
            Assert.Equal(32f, missingDefaults.PixelsPerUnit);
            Assert.Equal(3, missingDefaults.MaxRepairAttempts);
            Assert.Equal(0, missingDefaults.SelectedProviderIndex);

            // Corrupted JSON -> defaults
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(settingsPath, "{ not valid json");
            var corruptedDefaults = store.Load();
            Assert.Equal(32f, corruptedDefaults.PixelsPerUnit);
            Assert.Equal(3, corruptedDefaults.MaxRepairAttempts);

            // Out-of-range values -> clamped/normalized
            store.Save(new UserSettings
            {
                SelectedProviderIndex = 99,
                PixelsPerUnit = -5f,
                MaxRepairAttempts = -2
            });
            var normalized = store.Load();
            Assert.Equal(2, normalized.SelectedProviderIndex);
            Assert.Equal(32f, normalized.PixelsPerUnit);
            Assert.Equal(0, normalized.MaxRepairAttempts);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
