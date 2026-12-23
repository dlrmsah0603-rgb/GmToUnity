using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmToUnity.Core.Settings;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Desktop.ViewModels;

public partial class TranspileSettingsViewModel : ObservableObject
{
    private bool _suppressChangeNotification;

    public event EventHandler? SettingsChanged;
    [ObservableProperty]
    private float _pixelsPerUnit = 32f;

    [ObservableProperty]
    private bool _isSettingsVisible;

    [ObservableProperty]
    private int _selectedProviderIndex; // 0 = Gemini, 1 = OpenAI-Compatible, 2 = Mock (Dry-Run)

    [ObservableProperty]
    private string _apiEndpoint = LlmProviderSettings.DefaultGeminiEndpoint;

    [ObservableProperty]
    private string _modelName = LlmProviderSettings.DefaultGeminiModel;

    [ObservableProperty]
    private string _apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty;

    [ObservableProperty]
    private int _maxRepairAttempts = 3;

    [ObservableProperty]
    private string _unityManagedDllDir = string.Empty;

    [ObservableProperty]
    private bool _isFetchingModels;

    [ObservableProperty]
    private string _modelFetchStatus = "Click ↻ to load available models from the selected provider";

    private readonly LlmModelDiscoveryService _modelDiscoveryService = new();

    public ObservableCollection<string> AvailableModels { get; } =
    [
        LlmProviderSettings.DefaultGeminiModel,
        "gemini-3.5-flash",
        "gemini-3.5-flash-lite"
    ];

    public ObservableCollection<string> ProviderOptions { get; } =
    [
        "Gemini API",
        "OpenAI-Compatible (Ollama / vLLM / LM Studio)",
        "Mock (Dry-Run)"
    ];

    [RelayCommand]
    private void ToggleSettings()
    {
        IsSettingsVisible = !IsSettingsVisible;
    }

    [RelayCommand]
    private async Task RefreshModelsAsync()
    {
        if (IsFetchingModels)
        {
            return;
        }

        IsFetchingModels = true;
        ModelFetchStatus = "Loading models...";

        try
        {
            var settings = BuildLlmProviderSettings();
            var result = await _modelDiscoveryService.ListModelsAsync(settings);

            if (!result.Success)
            {
                ModelFetchStatus = result.ErrorMessage ?? "Failed to load models.";
                return;
            }

            var currentModel = ModelName;
            AvailableModels.Clear();
            foreach (var model in result.Models)
            {
                AvailableModels.Add(model);
            }

            if (AvailableModels.Count == 0)
            {
                ModelFetchStatus = "No compatible models returned by the endpoint.";
                return;
            }

            if (!string.IsNullOrWhiteSpace(currentModel) &&
                AvailableModels.Contains(currentModel))
            {
                ModelName = currentModel;
            }
            else if (string.IsNullOrWhiteSpace(currentModel) || SelectedProviderIndex == 2)
            {
                ModelName = AvailableModels[0];
            }

            ModelFetchStatus = $"Loaded {AvailableModels.Count} models.";
        }
        finally
        {
            IsFetchingModels = false;
        }
    }

    partial void OnSelectedProviderIndexChanged(int value)
    {
        if (value == 0)
        {
            if (ApiEndpoint == LlmProviderSettings.DefaultOpenAiEndpoint ||
                ApiEndpoint == "mock://local" ||
                string.IsNullOrWhiteSpace(ApiEndpoint))
            {
                ApiEndpoint = LlmProviderSettings.DefaultGeminiEndpoint;
            }

            if (ModelName == LlmProviderSettings.DefaultOpenAiModel ||
                ModelName == LlmProviderSettings.DefaultMockModel ||
                string.IsNullOrWhiteSpace(ModelName))
            {
                ModelName = LlmProviderSettings.DefaultGeminiModel;
            }

            if (string.IsNullOrWhiteSpace(ApiKey))
            {
                ApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty;
            }

            AvailableModels.Clear();
            AvailableModels.Add(LlmProviderSettings.DefaultGeminiModel);
            AvailableModels.Add("gemini-3.5-flash");
            AvailableModels.Add("gemini-3.5-flash-lite");
        }
        else if (value == 1)
        {
            if (ApiEndpoint == LlmProviderSettings.DefaultGeminiEndpoint ||
                ApiEndpoint == "mock://local" ||
                string.IsNullOrWhiteSpace(ApiEndpoint))
            {
                ApiEndpoint = LlmProviderSettings.DefaultOpenAiEndpoint;
            }

            if (ModelName == LlmProviderSettings.DefaultGeminiModel ||
                ModelName == LlmProviderSettings.DefaultMockModel ||
                string.IsNullOrWhiteSpace(ModelName))
            {
                ModelName = LlmProviderSettings.DefaultOpenAiModel;
            }

            AvailableModels.Clear();
            AvailableModels.Add(LlmProviderSettings.DefaultOpenAiModel);
        }
        else if (value == 2)
        {
            ApiEndpoint = "mock://local";
            ModelName = LlmProviderSettings.DefaultMockModel;

            AvailableModels.Clear();
            AvailableModels.Add(LlmProviderSettings.DefaultMockModel);
        }

        NotifySettingsChanged();
    }

    partial void OnPixelsPerUnitChanged(float value) => NotifySettingsChanged();
    partial void OnApiEndpointChanged(string value) => NotifySettingsChanged();
    partial void OnModelNameChanged(string value) => NotifySettingsChanged();
    partial void OnMaxRepairAttemptsChanged(int value) => NotifySettingsChanged();
    partial void OnUnityManagedDllDirChanged(string value) => NotifySettingsChanged();

    public void ApplyFrom(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _suppressChangeNotification = true;
        try
        {
            PixelsPerUnit = settings.PixelsPerUnit > 0f ? settings.PixelsPerUnit : 32f;
            SelectedProviderIndex = Math.Clamp(settings.SelectedProviderIndex, 0, 2);

            if (!string.IsNullOrWhiteSpace(settings.ApiEndpoint))
            {
                ApiEndpoint = settings.ApiEndpoint;
            }

            if (!string.IsNullOrWhiteSpace(settings.ModelName))
            {
                ModelName = settings.ModelName;
                if (!AvailableModels.Contains(settings.ModelName))
                {
                    AvailableModels.Insert(0, settings.ModelName);
                }
            }

            MaxRepairAttempts = Math.Max(0, settings.MaxRepairAttempts);
            UnityManagedDllDir = settings.UnityManagedDllDir ?? string.Empty;
        }
        finally
        {
            _suppressChangeNotification = false;
        }
    }

    public void CaptureTo(UserSettings target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.PixelsPerUnit = PixelsPerUnit > 0f ? PixelsPerUnit : 32f;
        target.SelectedProviderIndex = Math.Clamp(SelectedProviderIndex, 0, 2);
        target.ApiEndpoint = ApiEndpoint?.Trim() ?? string.Empty;
        target.ModelName = ModelName?.Trim() ?? string.Empty;
        target.MaxRepairAttempts = Math.Max(0, MaxRepairAttempts);
        target.UnityManagedDllDir = UnityManagedDllDir?.Trim() ?? string.Empty;
    }

    private void NotifySettingsChanged()
    {
        if (!_suppressChangeNotification)
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public float GetEffectivePixelsPerUnit()
    {
        var effectivePpu = PixelsPerUnit > 0f ? PixelsPerUnit : 32f;
        PixelsPerUnit = effectivePpu;
        return effectivePpu;
    }

    public LlmProviderSettings BuildLlmProviderSettings()
    {
        if (SelectedProviderIndex == 2)
        {
            var mockSettings = LlmProviderSettings.CreateMockDefault();
            mockSettings.MaxRepairAttempts = Math.Max(0, MaxRepairAttempts);
            return mockSettings;
        }

        return new LlmProviderSettings
        {
            Provider = SelectedProviderIndex == 1 ? LlmProviderKind.OpenAiCompatible : LlmProviderKind.Gemini,
            EndpointUrl = ApiEndpoint.Trim(),
            ModelName = ModelName.Trim(),
            ApiKey = ApiKey.Trim(),
            MaxRepairAttempts = Math.Max(0, MaxRepairAttempts)
        };
    }

    public RoslynCSharpValidator CreateValidator() => new(new RoslynValidatorOptions
    {
        UnityManagedDllDirectory = string.IsNullOrWhiteSpace(UnityManagedDllDir) ? null : UnityManagedDllDir.Trim()
    });
}
