using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Desktop.ViewModels;

public partial class TranspileSettingsViewModel : ObservableObject
{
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
