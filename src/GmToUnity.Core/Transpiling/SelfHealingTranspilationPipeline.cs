using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Transpiling;

public sealed record TranspileAttemptRecord(
    int AttemptNumber,
    string CSharpCode,
    ValidationResult Validation,
    string? TranspilerError = null);

public sealed record PipelineTranspileResult(
    string ResourceName,
    string UnityClassName,
    bool Success,
    string CSharpCode,
    IReadOnlyList<string> RequiredComponents,
    IReadOnlyList<string> Notes,
    IReadOnlyList<TranspileAttemptRecord> Attempts,
    bool FromCache = false);

public sealed record TranspileProgressEvent(
    string ResourceName,
    int CurrentIndex,
    int TotalCount,
    string Stage,
    string Message);

/// <summary>
/// Orchestrates GML -> C# transpilation with Roslyn static verification and automatic self-healing repair retries.
/// </summary>
public sealed class SelfHealingTranspilationPipeline
{
    private readonly ILlmTranspiler _transpiler;
    private readonly ICSharpValidator _validator;
    private readonly ITranspilationCache? _cache;

    public SelfHealingTranspilationPipeline(
        ILlmTranspiler transpiler,
        ICSharpValidator validator,
        ITranspilationCache? cache = null)
    {
        _transpiler = transpiler ?? throw new ArgumentNullException(nameof(transpiler));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _cache = cache;
    }

    public Task<PipelineTranspileResult> TranspileScriptAsync(
        ScriptIr script,
        ProjectIr project,
        IReadOnlyList<SourceFileInput>? companionSources = null,
        int maxRepairAttempts = 3,
        IProgress<TranspileProgressEvent>? progress = null,
        CancellationToken ct = default)
    {
        var events = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Path.GetFileName(script.RelativeGmlPath)] = script.GmlCode
        };

        var request = new TranspileRequest(
            ResourceName: script.Name,
            UnityClassName: script.UnityClassName,
            ParentClassName: null,
            EventsGml: events,
            ContextSummary: GmlPromptBuilder.BuildProjectContextSummary(project),
            IsScript: true);

        var mergedCompanions = BuildCompanionSources(project, script.Name, companionSources);

        return RunWithSelfHealingAsync(
            request,
            $"{script.UnityClassName}.cs",
            mergedCompanions,
            project.Options.PixelsPerUnit,
            maxRepairAttempts,
            progress,
            currentIndex: 1,
            totalCount: 1,
            onSuccess: code => script.GeneratedCSharpCode = code,
            ct);
    }

    public Task<PipelineTranspileResult> TranspileObjectAsync(
        ObjectIr obj,
        ProjectIr project,
        IReadOnlyList<SourceFileInput>? companionSources = null,
        int maxRepairAttempts = 3,
        IProgress<TranspileProgressEvent>? progress = null,
        CancellationToken ct = default)
    {
        var events = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ev in obj.Events)
        {
            var key = $"{ev.DisplayName} ({ev.GmlFileName})";
            events[key] = ev.GmlCode;
        }

        var parentClassName = ResolveParentClassName(obj, project);

        var request = new TranspileRequest(
            ResourceName: obj.Name,
            UnityClassName: obj.UnityClassName,
            ParentClassName: parentClassName,
            EventsGml: events,
            ContextSummary: GmlPromptBuilder.BuildProjectContextSummary(project),
            IsScript: false);

        var mergedCompanions = BuildCompanionSources(project, obj.Name, companionSources);

        return RunWithSelfHealingAsync(
            request,
            $"{obj.UnityClassName}.cs",
            mergedCompanions,
            project.Options.PixelsPerUnit,
            maxRepairAttempts,
            progress,
            currentIndex: 1,
            totalCount: 1,
            onSuccess: code => obj.GeneratedCSharpCode = code,
            ct);
    }

    public Task<PipelineTranspileResult> TranspileRoomCreationCodeAsync(
        RoomIr room,
        ProjectIr project,
        IReadOnlyList<SourceFileInput>? companionSources = null,
        int maxRepairAttempts = 3,
        IProgress<TranspileProgressEvent>? progress = null,
        CancellationToken ct = default)
    {
        var events = BuildRoomCreationEvents(room);
        var className = ResolveRoomBootstrapperClassName(room);
        room.UnityBootstrapperClassName = className;

        var request = new TranspileRequest(
            ResourceName: room.Name,
            UnityClassName: className,
            ParentClassName: "MonoBehaviour",
            EventsGml: events,
            ContextSummary: GmlPromptBuilder.BuildProjectContextSummary(project),
            IsScript: false);

        var mergedCompanions = BuildCompanionSources(project, room.Name, companionSources);

        return RunWithSelfHealingAsync(
            request,
            $"{className}.cs",
            mergedCompanions,
            project.Options.PixelsPerUnit,
            maxRepairAttempts,
            progress,
            currentIndex: 1,
            totalCount: 1,
            onSuccess: code => room.GeneratedCreationCodeCSharp = code,
            ct);
    }

    public Task<PipelineTranspileResult> TranspileShaderAsync(
        ShaderIr shader,
        ProjectIr project,
        int maxRepairAttempts = 3,
        IProgress<TranspileProgressEvent>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(project);

        var unityShaderName = string.IsNullOrWhiteSpace(shader.UnityShaderName)
            ? $"GmToUnity/{shader.Name}"
            : shader.UnityShaderName;
        shader.UnityShaderName = unityShaderName;

        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(shader.VertexSource))
        {
            sources[$"{shader.Name}.vsh"] = shader.VertexSource;
        }
        if (!string.IsNullOrWhiteSpace(shader.FragmentSource))
        {
            sources[$"{shader.Name}.fsh"] = shader.FragmentSource;
        }

        var request = new TranspileRequest(
            ResourceName: shader.Name,
            UnityClassName: unityShaderName,
            ParentClassName: null,
            EventsGml: sources,
            ContextSummary: null,
            IsScript: false,
            IsShader: true);

        return RunShaderWithSelfHealingAsync(
            request,
            project.Options.PixelsPerUnit,
            maxRepairAttempts,
            progress,
            currentIndex: 1,
            totalCount: 1,
            onSuccess: code => shader.GeneratedUnityShaderCode = code,
            ct);
    }

    public async Task<IReadOnlyList<PipelineTranspileResult>> TranspileProjectAsync(
        ProjectIr project,
        int maxRepairAttempts = 3,
        IProgress<TranspileProgressEvent>? progress = null,
        CancellationToken ct = default,
        bool includeRoomCreationCode = false,
        bool includeShaders = false)
    {
        var results = new List<PipelineTranspileResult>();
        var companionSources = new List<SourceFileInput>();
        var orderedObjects = OrderObjectsTopologically(project.Objects);
        var roomsWithCreationCode = includeRoomCreationCode
            ? project.Rooms.Where(r => BuildRoomCreationEvents(r).Count > 0).ToList()
            : [];
        var shadersToTranspile = includeShaders
            ? project.Shaders.Where(s => !string.IsNullOrWhiteSpace(s.VertexSource) || !string.IsNullOrWhiteSpace(s.FragmentSource)).ToList()
            : [];
        var total = project.Scripts.Count + orderedObjects.Count + roomsWithCreationCode.Count + shadersToTranspile.Count;
        var index = 0;

        foreach (var script in project.Scripts)
        {
            ct.ThrowIfCancellationRequested();
            index++;
            var events = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [Path.GetFileName(script.RelativeGmlPath)] = script.GmlCode
            };
            var req = new TranspileRequest(
                script.Name,
                script.UnityClassName,
                null,
                events,
                GmlPromptBuilder.BuildProjectContextSummary(project),
                IsScript: true);

            var scriptCompanions = BuildCompanionSources(project, script.Name, companionSources);
            var result = await RunWithSelfHealingAsync(
                req,
                $"{script.UnityClassName}.cs",
                scriptCompanions,
                project.Options.PixelsPerUnit,
                maxRepairAttempts,
                progress,
                index,
                total,
                code => script.GeneratedCSharpCode = code,
                ct);

            results.Add(result);
            if (result.Success && !string.IsNullOrWhiteSpace(result.CSharpCode))
            {
                companionSources.Add(new SourceFileInput($"{script.UnityClassName}.cs", result.CSharpCode));
            }
        }

        foreach (var obj in orderedObjects)
        {
            ct.ThrowIfCancellationRequested();
            index++;

            var events = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var ev in obj.Events)
            {
                events[$"{ev.DisplayName} ({ev.GmlFileName})"] = ev.GmlCode;
            }

            var parentClassName = ResolveParentClassName(obj, project);

            var req = new TranspileRequest(
                obj.Name,
                obj.UnityClassName,
                parentClassName,
                events,
                GmlPromptBuilder.BuildProjectContextSummary(project),
                IsScript: false);

            var stepCompanions = BuildCompanionSources(project, obj.Name, companionSources);
            var result = await RunWithSelfHealingAsync(
                req,
                $"{obj.UnityClassName}.cs",
                stepCompanions,
                project.Options.PixelsPerUnit,
                maxRepairAttempts,
                progress,
                index,
                total,
                code => obj.GeneratedCSharpCode = code,
                ct);

            results.Add(result);
            if (result.Success && !string.IsNullOrWhiteSpace(result.CSharpCode))
            {
                companionSources.Add(new SourceFileInput($"{obj.UnityClassName}.cs", result.CSharpCode));
            }
        }

        foreach (var room in roomsWithCreationCode)
        {
            ct.ThrowIfCancellationRequested();
            index++;

            var events = BuildRoomCreationEvents(room);
            var className = ResolveRoomBootstrapperClassName(room);
            room.UnityBootstrapperClassName = className;

            var req = new TranspileRequest(
                room.Name,
                className,
                "MonoBehaviour",
                events,
                GmlPromptBuilder.BuildProjectContextSummary(project),
                IsScript: false);

            var roomCompanions = BuildCompanionSources(project, room.Name, companionSources);
            var result = await RunWithSelfHealingAsync(
                req,
                $"{className}.cs",
                roomCompanions,
                project.Options.PixelsPerUnit,
                maxRepairAttempts,
                progress,
                index,
                total,
                code => room.GeneratedCreationCodeCSharp = code,
                ct);

            results.Add(result);
            if (result.Success && !string.IsNullOrWhiteSpace(result.CSharpCode))
            {
                companionSources.Add(new SourceFileInput($"{className}.cs", result.CSharpCode));
            }
        }

        foreach (var shader in shadersToTranspile)
        {
            ct.ThrowIfCancellationRequested();
            index++;

            var unityShaderName = string.IsNullOrWhiteSpace(shader.UnityShaderName)
                ? $"GmToUnity/{shader.Name}"
                : shader.UnityShaderName;
            shader.UnityShaderName = unityShaderName;

            var sources = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(shader.VertexSource))
            {
                sources[$"{shader.Name}.vsh"] = shader.VertexSource;
            }
            if (!string.IsNullOrWhiteSpace(shader.FragmentSource))
            {
                sources[$"{shader.Name}.fsh"] = shader.FragmentSource;
            }

            var req = new TranspileRequest(
                shader.Name,
                unityShaderName,
                null,
                sources,
                ContextSummary: null,
                IsScript: false,
                IsShader: true);

            var result = await RunShaderWithSelfHealingAsync(
                req,
                project.Options.PixelsPerUnit,
                maxRepairAttempts,
                progress,
                index,
                total,
                code => shader.GeneratedUnityShaderCode = code,
                ct);

            results.Add(result);
        }

        return results;
    }

    public static IReadOnlyList<ObjectIr> OrderObjectsTopologically(IReadOnlyList<ObjectIr> objects)
    {
        var byName = objects.ToDictionary(o => o.Name, StringComparer.OrdinalIgnoreCase);
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 0=unvisited, 1=visiting, 2=done
        var ordered = new List<ObjectIr>(objects.Count);

        void Visit(ObjectIr obj)
        {
            var currentState = state.GetValueOrDefault(obj.Name);
            if (currentState == 2)
            {
                return;
            }

            if (currentState == 1)
            {
                // Cycle guard: break cleanly without infinite recursion
                return;
            }

            state[obj.Name] = 1;
            if (!string.IsNullOrWhiteSpace(obj.ParentObjectName) &&
                byName.TryGetValue(obj.ParentObjectName, out var parent))
            {
                Visit(parent);
            }

            state[obj.Name] = 2;
            ordered.Add(obj);
        }

        foreach (var obj in objects.OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase))
        {
            Visit(obj);
        }

        return ordered;
    }

    public static IReadOnlyList<SourceFileInput> BuildCompanionSources(
        ProjectIr project,
        string excludeResourceName,
        IReadOnlyList<SourceFileInput>? explicitCompanions = null)
    {
        var merged = new Dictionary<string, SourceFileInput>(StringComparer.OrdinalIgnoreCase);

        if (explicitCompanions is not null)
        {
            foreach (var src in explicitCompanions)
            {
                if (!string.IsNullOrWhiteSpace(src.Code))
                {
                    merged[src.FileName] = src;
                }
            }
        }

        foreach (var script in project.Scripts)
        {
            if (script.Name.Equals(excludeResourceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = $"{script.UnityClassName}.cs";
            if (!merged.ContainsKey(fileName) && !string.IsNullOrWhiteSpace(script.GeneratedCSharpCode))
            {
                merged[fileName] = new SourceFileInput(fileName, script.GeneratedCSharpCode);
            }
        }

        foreach (var otherObj in project.Objects)
        {
            if (otherObj.Name.Equals(excludeResourceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = $"{otherObj.UnityClassName}.cs";
            if (merged.ContainsKey(fileName))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(otherObj.GeneratedCSharpCode))
            {
                merged[fileName] = new SourceFileInput(fileName, otherObj.GeneratedCSharpCode);
                continue;
            }

            var parentClass = ResolveParentClassName(otherObj, project) ?? "GmBehaviour";

            var stubCode = $$"""
                using GmToUnity.Runtime;

                namespace GmToUnity.Generated
                {
                    public class {{otherObj.UnityClassName}} : {{parentClass}} { }
                }
                """;
            merged[fileName] = new SourceFileInput(fileName, stubCode);
        }

        return merged.Values.ToList();
    }

    private static string? ResolveParentClassName(ObjectIr obj, ProjectIr project)
    {
        if (string.IsNullOrWhiteSpace(obj.ParentObjectName))
        {
            return null;
        }

        var parentObj = project.Objects.FirstOrDefault(
            o => o.Name.Equals(obj.ParentObjectName, StringComparison.OrdinalIgnoreCase));
        return parentObj?.UnityClassName;
    }

    private static string ResolveRoomBootstrapperClassName(RoomIr room) =>
        string.IsNullOrWhiteSpace(room.UnityBootstrapperClassName)
            ? $"{CoordinateConverter.ToPascalCaseIdentifier(room.Name)}RoomBootstrap"
            : room.UnityBootstrapperClassName;

    private static Dictionary<string, string> BuildRoomCreationEvents(RoomIr room)
    {
        var events = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(room.CreationCodeGml))
        {
            events["RoomCreationCode.gml"] = room.CreationCodeGml;
        }

        foreach (var inst in room.Layers.SelectMany(l => l.Instances))
        {
            if (!string.IsNullOrWhiteSpace(inst.CreationCodeGml))
            {
                events[$"Instance:{inst.InstanceName} ({inst.ObjectName})"] = inst.CreationCodeGml;
            }
        }

        return events;
    }

    private static readonly TimeSpan[] TransientRetryDelays =
    [
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5)
    ];

    private async Task<TranspileResult> CallTranspilerWithRetryAsync(
        TranspileRequest request,
        IProgress<TranspileProgressEvent>? progress,
        int currentIndex,
        int totalCount,
        CancellationToken ct)
    {
        var maxRetries = TransientRetryDelays.Length;
        TranspileResult lastResult = new(false, string.Empty, "LLM call did not execute.");

        for (var retry = 0; retry <= maxRetries; retry++)
        {
            ct.ThrowIfCancellationRequested();

            lastResult = await _transpiler.TranspileAsync(request, ct);
            if (lastResult.Success || retry == maxRetries || !IsTransientLlmError(lastResult.ErrorMessage))
            {
                return lastResult;
            }

            var delay = TransientRetryDelays[retry];
            progress?.Report(new TranspileProgressEvent(
                request.ResourceName,
                currentIndex,
                totalCount,
                "Retrying",
                $"[{currentIndex}/{totalCount}] {request.ResourceName}: Transient LLM error, retrying in {delay.TotalSeconds:0}s ({retry + 1}/{maxRetries}) - {lastResult.ErrorMessage}"));

            await Task.Delay(delay, ct);
        }

        return lastResult;
    }

    internal static bool IsTransientLlmError(string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            return false;
        }

        return errorMessage.Contains("Timeout", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("HTTP 429", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("HTTP 500", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("HTTP 502", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("HTTP 503", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("HTTP 504", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("resource exhausted", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("temporarily unavailable", StringComparison.OrdinalIgnoreCase) ||
               errorMessage.Contains("Service Unavailable", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<PipelineTranspileResult> RunWithSelfHealingAsync(
        TranspileRequest baseRequest,
        string fileName,
        IReadOnlyList<SourceFileInput>? companionSources,
        float pixelsPerUnit,
        int maxRepairAttempts,
        IProgress<TranspileProgressEvent>? progress,
        int currentIndex,
        int totalCount,
        Action<string> onSuccess,
        CancellationToken ct)
    {
        string? cacheKey = null;
        if (_cache is not null)
        {
            cacheKey = TranspilationCacheKeyBuilder.ComputeKey(baseRequest, pixelsPerUnit);
            if (_cache.TryGet(cacheKey, out var cached) && cached is not null && !string.IsNullOrWhiteSpace(cached.CSharpCode))
            {
                var cachedValidation = _validator.Validate(cached.CSharpCode, fileName, companionSources);
                if (cachedValidation.IsValid)
                {
                    onSuccess(cached.CSharpCode);
                    progress?.Report(new TranspileProgressEvent(
                        baseRequest.ResourceName,
                        currentIndex,
                        totalCount,
                        "Cached",
                        $"[{currentIndex}/{totalCount}] {baseRequest.ResourceName} -> {baseRequest.UnityClassName} reused from cache (Roslyn verified)."));

                    return new PipelineTranspileResult(
                        baseRequest.ResourceName,
                        baseRequest.UnityClassName,
                        true,
                        cached.CSharpCode,
                        cached.RequiredComponents,
                        cached.Notes,
                        [],
                        FromCache: true);
                }
            }
        }

        var totalAttemptsAllowed = Math.Max(0, maxRepairAttempts) + 1;
        var attempts = new List<TranspileAttemptRecord>();
        var systemPrompt = GmlPromptBuilder.BuildSystemPrompt();
        var userPrompt = GmlPromptBuilder.BuildUserPrompt(baseRequest);

        string latestCode = string.Empty;
        IReadOnlyList<string> latestComponents = [];
        IReadOnlyList<string> latestNotes = [];

        for (var attempt = 1; attempt <= totalAttemptsAllowed; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            var stage = attempt == 1 ? "Transpiling" : $"Self-Healing ({attempt - 1}/{maxRepairAttempts})";
            progress?.Report(new TranspileProgressEvent(
                baseRequest.ResourceName,
                currentIndex,
                totalCount,
                stage,
                $"[{currentIndex}/{totalCount}] {baseRequest.ResourceName}: {stage} via {_transpiler.ProviderName}..."));

            var request = baseRequest with
            {
                SystemPrompt = systemPrompt,
                UserPrompt = userPrompt
            };

            var llmResult = await CallTranspilerWithRetryAsync(request, progress, currentIndex, totalCount, ct);
            if (!llmResult.Success)
            {
                var failedValidation = new ValidationResult(
                    false,
                    [new ValidationDiagnostic("LLM001", "Error", llmResult.ErrorMessage ?? "LLM call failed.", 1, 1)]);
                attempts.Add(new TranspileAttemptRecord(attempt, string.Empty, failedValidation, llmResult.ErrorMessage));
                progress?.Report(new TranspileProgressEvent(
                    baseRequest.ResourceName,
                    currentIndex,
                    totalCount,
                    "Error",
                    $"[{currentIndex}/{totalCount}] {baseRequest.ResourceName}: LLM error - {llmResult.ErrorMessage}"));
                break;
            }

            latestCode = llmResult.CSharpCode;
            latestComponents = llmResult.RequiredComponents ?? [];
            latestNotes = llmResult.Notes ?? [];

            var validation = _validator.Validate(latestCode, fileName, companionSources);
            attempts.Add(new TranspileAttemptRecord(attempt, latestCode, validation));

            if (validation.IsValid)
            {
                onSuccess(latestCode);
                if (_cache is not null && cacheKey is not null)
                {
                    _cache.Set(cacheKey, new TranspilationCacheEntry(
                        cacheKey,
                        baseRequest.ResourceName,
                        baseRequest.UnityClassName,
                        latestCode,
                        latestComponents,
                        latestNotes,
                        DateTimeOffset.UtcNow));
                }

                progress?.Report(new TranspileProgressEvent(
                    baseRequest.ResourceName,
                    currentIndex,
                    totalCount,
                    "Passed",
                    $"[{currentIndex}/{totalCount}] {baseRequest.ResourceName} -> {baseRequest.UnityClassName} passed Roslyn verification (attempt {attempt})."));

                return new PipelineTranspileResult(
                    baseRequest.ResourceName,
                    baseRequest.UnityClassName,
                    true,
                    latestCode,
                    latestComponents,
                    latestNotes,
                    attempts);
            }

            progress?.Report(new TranspileProgressEvent(
                baseRequest.ResourceName,
                currentIndex,
                totalCount,
                "RoslynFailed",
                $"[{currentIndex}/{totalCount}] {baseRequest.ResourceName}: Roslyn reported {validation.Diagnostics.Count} error(s) on attempt {attempt}."));

            if (attempt < totalAttemptsAllowed)
            {
                userPrompt = GmlPromptBuilder.BuildRepairPrompt(baseRequest, latestCode, validation.Diagnostics);
            }
        }

        // Preserve latest generated C# even on exhaustion so the user can inspect/fix it in UI
        if (!string.IsNullOrWhiteSpace(latestCode))
        {
            onSuccess(latestCode);
        }

        return new PipelineTranspileResult(
            baseRequest.ResourceName,
            baseRequest.UnityClassName,
            false,
            latestCode,
            latestComponents,
            latestNotes,
            attempts);
    }

    private async Task<PipelineTranspileResult> RunShaderWithSelfHealingAsync(
        TranspileRequest baseRequest,
        float pixelsPerUnit,
        int maxRepairAttempts,
        IProgress<TranspileProgressEvent>? progress,
        int currentIndex,
        int totalCount,
        Action<string> onSuccess,
        CancellationToken ct)
    {
        string? cacheKey = null;
        if (_cache is not null)
        {
            cacheKey = TranspilationCacheKeyBuilder.ComputeKey(baseRequest, pixelsPerUnit);
            if (_cache.TryGet(cacheKey, out var cached) && cached is not null && !string.IsNullOrWhiteSpace(cached.CSharpCode))
            {
                var cachedValidation = ShaderStructureValidator.Validate(cached.CSharpCode);
                if (cachedValidation.IsValid)
                {
                    onSuccess(cached.CSharpCode);
                    progress?.Report(new TranspileProgressEvent(
                        baseRequest.ResourceName,
                        currentIndex,
                        totalCount,
                        "Cached",
                        $"[{currentIndex}/{totalCount}] Shader {baseRequest.ResourceName} reused from cache (structure verified)."));

                    return new PipelineTranspileResult(
                        baseRequest.ResourceName,
                        baseRequest.UnityClassName,
                        true,
                        cached.CSharpCode,
                        cached.RequiredComponents,
                        cached.Notes,
                        [],
                        FromCache: true);
                }
            }
        }

        var totalAttemptsAllowed = Math.Max(0, maxRepairAttempts) + 1;
        var attempts = new List<TranspileAttemptRecord>();
        var systemPrompt = GmlPromptBuilder.BuildShaderSystemPrompt();
        var userPrompt = GmlPromptBuilder.BuildShaderUserPrompt(baseRequest);

        string latestCode = string.Empty;
        IReadOnlyList<string> latestComponents = [];
        IReadOnlyList<string> latestNotes = [];

        for (var attempt = 1; attempt <= totalAttemptsAllowed; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            var stage = attempt == 1 ? "TranspilingShader" : $"RepairingShader ({attempt - 1}/{maxRepairAttempts})";
            progress?.Report(new TranspileProgressEvent(
                baseRequest.ResourceName,
                currentIndex,
                totalCount,
                stage,
                $"[{currentIndex}/{totalCount}] Shader {baseRequest.ResourceName}: {stage} via {_transpiler.ProviderName}..."));

            var request = baseRequest with
            {
                SystemPrompt = systemPrompt,
                UserPrompt = userPrompt
            };

            var llmResult = await CallTranspilerWithRetryAsync(request, progress, currentIndex, totalCount, ct);
            if (!llmResult.Success)
            {
                var failedValidation = new ValidationResult(
                    false,
                    [new ValidationDiagnostic("LLM001", "Error", llmResult.ErrorMessage ?? "LLM call failed.", 1, 1)]);
                attempts.Add(new TranspileAttemptRecord(attempt, string.Empty, failedValidation, llmResult.ErrorMessage));
                progress?.Report(new TranspileProgressEvent(
                    baseRequest.ResourceName,
                    currentIndex,
                    totalCount,
                    "Error",
                    $"[{currentIndex}/{totalCount}] Shader {baseRequest.ResourceName}: LLM error - {llmResult.ErrorMessage}"));
                break;
            }

            latestCode = llmResult.CSharpCode;
            latestComponents = llmResult.RequiredComponents ?? [];
            latestNotes = llmResult.Notes ?? [];

            var validation = ShaderStructureValidator.Validate(latestCode);
            attempts.Add(new TranspileAttemptRecord(attempt, latestCode, validation));

            if (validation.IsValid)
            {
                onSuccess(latestCode);
                if (_cache is not null && cacheKey is not null)
                {
                    _cache.Set(cacheKey, new TranspilationCacheEntry(
                        cacheKey,
                        baseRequest.ResourceName,
                        baseRequest.UnityClassName,
                        latestCode,
                        latestComponents,
                        latestNotes,
                        DateTimeOffset.UtcNow));
                }

                progress?.Report(new TranspileProgressEvent(
                    baseRequest.ResourceName,
                    currentIndex,
                    totalCount,
                    "Passed",
                    $"[{currentIndex}/{totalCount}] Shader {baseRequest.ResourceName} -> {baseRequest.UnityClassName} passed structure validation (attempt {attempt})."));

                return new PipelineTranspileResult(
                    baseRequest.ResourceName,
                    baseRequest.UnityClassName,
                    true,
                    latestCode,
                    latestComponents,
                    latestNotes,
                    attempts);
            }

            progress?.Report(new TranspileProgressEvent(
                baseRequest.ResourceName,
                currentIndex,
                totalCount,
                "ShaderValidationFailed",
                $"[{currentIndex}/{totalCount}] Shader {baseRequest.ResourceName}: Structure validation reported {validation.Diagnostics.Count} error(s) on attempt {attempt}."));

            if (attempt < totalAttemptsAllowed)
            {
                userPrompt = GmlPromptBuilder.BuildShaderRepairPrompt(baseRequest, latestCode, validation.Diagnostics);
            }
        }

        if (!string.IsNullOrWhiteSpace(latestCode))
        {
            onSuccess(latestCode);
        }

        return new PipelineTranspileResult(
            baseRequest.ResourceName,
            baseRequest.UnityClassName,
            false,
            latestCode,
            latestComponents,
            latestNotes,
            attempts);
    }
}
