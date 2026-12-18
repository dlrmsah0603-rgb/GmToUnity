using System.Globalization;
using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Cli;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--help", StringComparer.OrdinalIgnoreCase) || args.Contains("-h", StringComparer.OrdinalIgnoreCase))
        {
            PrintUsage();
            return args.Length == 0 ? 1 : 0;
        }

        string? yypPath = null;
        string? outputPath = null;
        string? scriptsOutDir = null;
        string? exportUnityDir = null;
        string? unityManagedDir = null;
        float ppu = 32f;

        bool runTranspile = false;
        bool includeStubs = true;
        bool includeRoomCode = true;
        string providerArg = "gemini";
        string? endpointArg = null;
        string? modelArg = null;
        string? apiKeyArg = null;
        int maxRetries = 3;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg.Equals("--out", StringComparison.OrdinalIgnoreCase) || arg.Equals("-o", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--out", out outputPath)) return 1;
            }
            else if (arg.Equals("--ppu", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--ppu", out var rawPpu) ||
                    !float.TryParse(rawPpu, NumberStyles.Float, CultureInfo.InvariantCulture, out ppu) || ppu <= 0f)
                {
                    Console.Error.WriteLine("Error: --ppu requires a positive number.");
                    return 1;
                }
            }
            else if (arg.Equals("--transpile", StringComparison.OrdinalIgnoreCase))
            {
                runTranspile = true;
            }
            else if (arg.Equals("--dry-run", StringComparison.OrdinalIgnoreCase))
            {
                runTranspile = true;
                providerArg = "mock";
            }
            else if (arg.Equals("--no-room-code", StringComparison.OrdinalIgnoreCase))
            {
                includeRoomCode = false;
            }
            else if (arg.Equals("--provider", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--provider", out providerArg!)) return 1;
            }
            else if (arg.Equals("--endpoint", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--endpoint", out endpointArg)) return 1;
            }
            else if (arg.Equals("--model", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--model", out modelArg)) return 1;
            }
            else if (arg.Equals("--api-key", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--api-key", out apiKeyArg)) return 1;
            }
            else if (arg.Equals("--max-retries", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--max-retries", out var rawRetries) ||
                    !int.TryParse(rawRetries, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxRetries) || maxRetries < 0)
                {
                    Console.Error.WriteLine("Error: --max-retries requires a non-negative integer.");
                    return 1;
                }
            }
            else if (arg.Equals("--scripts-out", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--scripts-out", out scriptsOutDir)) return 1;
            }
            else if (arg.Equals("--unity-managed", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--unity-managed", out unityManagedDir)) return 1;
            }
            else if (arg.Equals("--export-unity", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadArgValue(args, ref i, "--export-unity", out exportUnityDir)) return 1;
            }
            else if (arg.Equals("--no-stubs", StringComparison.OrdinalIgnoreCase))
            {
                includeStubs = false;
            }
            else if (yypPath is null && !arg.StartsWith('-'))
            {
                yypPath = arg;
            }
            else
            {
                Console.Error.WriteLine($"Error: Unexpected argument '{arg}'.");
                PrintUsage();
                return 1;
            }
        }

        if (string.IsNullOrWhiteSpace(yypPath))
        {
            Console.Error.WriteLine("Error: Path to .yyp file is required.");
            PrintUsage();
            return 1;
        }

        try
        {
            var loader = new GmsProjectLoader();
            var projectIr = loader.Load(yypPath, new ConversionOptions { PixelsPerUnit = ppu });

            var totalEvents = projectIr.Objects.Sum(o => o.Events.Count);
            var totalInstances = projectIr.Rooms.Sum(r => r.Layers.Sum(l => l.Instances.Count));

            Console.WriteLine($"Project:      {projectIr.ProjectName} (GMS resourceVersion: {projectIr.GmsResourceVersion})");
            Console.WriteLine($"PPU:          {projectIr.Options.PixelsPerUnit}");
            Console.WriteLine($"Sprites:      {projectIr.Sprites.Count}");
            Console.WriteLine($"Objects:      {projectIr.Objects.Count} ({totalEvents} events)");
            Console.WriteLine($"Rooms:        {projectIr.Rooms.Count} ({totalInstances} instances)");
            Console.WriteLine($"Scripts:      {projectIr.Scripts.Count}");
            Console.WriteLine($"Other Stubs:  {projectIr.OtherResources.Count}");
            Console.WriteLine($"Dependencies: {projectIr.Dependencies.Nodes.Count} nodes, {projectIr.Dependencies.Edges.Count} edges");
            Console.WriteLine($"Warnings:     {projectIr.Warnings.Count}");

            foreach (var warning in projectIr.Warnings)
            {
                Console.WriteLine($"  [WARN] {warning}");
            }

            var exitCode = 0;

            if (runTranspile)
            {
                var settings = BuildLlmSettings(providerArg, endpointArg, modelArg, apiKeyArg, maxRetries);
                var transpiler = LlmTranspilerFactory.Create(settings);
                var validator = new RoslynCSharpValidator(new RoslynValidatorOptions
                {
                    UnityManagedDllDirectory = unityManagedDir
                });

                var pipeline = new SelfHealingTranspilationPipeline(transpiler, validator);
                var progress = new Progress<TranspileProgressEvent>(e => Console.WriteLine(e.Message));

                Console.WriteLine();
                Console.WriteLine($"Starting transpilation with {transpiler.ProviderName} (Model: {settings.ModelName}, MaxRetries: {settings.MaxRepairAttempts})...");

                var results = await pipeline.TranspileProjectAsync(
                    projectIr,
                    settings.MaxRepairAttempts,
                    progress,
                    includeRoomCreationCode: includeRoomCode);
                var passed = results.Count(r => r.Success);
                Console.WriteLine($"Transpilation finished: {passed}/{results.Count} passed Roslyn verification.");

                foreach (var failed in results.Where(r => !r.Success))
                {
                    exitCode = 1;
                    var lastAttempt = failed.Attempts.LastOrDefault();
                    Console.Error.WriteLine($"  [FAILED] {failed.ResourceName} ({failed.UnityClassName}) after {failed.Attempts.Count} attempt(s):");
                    if (lastAttempt is not null)
                    {
                        foreach (var diag in lastAttempt.Validation.Diagnostics)
                        {
                            Console.Error.WriteLine($"    - [{diag.Id}] L{diag.Line}:C{diag.Column} {diag.Message}");
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(scriptsOutDir))
                {
                    Directory.CreateDirectory(scriptsOutDir);
                    foreach (var r in results.Where(r => !string.IsNullOrWhiteSpace(r.CSharpCode)))
                    {
                        var csPath = Path.Combine(scriptsOutDir, $"{r.UnityClassName}.cs");
                        await File.WriteAllTextAsync(csPath, r.CSharpCode);
                    }

                    Console.WriteLine($"Wrote C# files: {Path.GetFullPath(scriptsOutDir)}");
                }
            }

            if (!string.IsNullOrWhiteSpace(exportUnityDir))
            {
                var exporter = new UnityPackageExporter();
                var exportResult = exporter.Export(projectIr, exportUnityDir, new UnityExportOptions
                {
                    IncludeStubScriptsForUntranspiled = includeStubs
                });

                Console.WriteLine();
                Console.WriteLine($"Exported Unity Package: {exportResult.OutputDirectory}");
                Console.WriteLine($"  project_ir.json: {exportResult.ProjectIrJsonPath}");
                Console.WriteLine($"  Sprites copied:  {exportResult.SpritesCopied}");
                Console.WriteLine($"  Scripts written: {exportResult.ScriptsWritten} (stubs: {exportResult.StubScriptsGenerated})");
                Console.WriteLine($"  Bridge files:    {exportResult.RuntimeFilesWritten} Runtime, {exportResult.EditorFilesWritten} Editor");
                foreach (var warn in exportResult.Warnings)
                {
                    Console.WriteLine($"  [WARN] {warn}");
                }
            }

            if (!string.IsNullOrWhiteSpace(outputPath))
            {
                ProjectIrSerializer.WriteToFile(projectIr, outputPath);
                Console.WriteLine($"Exported IR:  {Path.GetFullPath(outputPath)}");
            }

            return exitCode;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to process GMS2 project: {ex.Message}");
            return 1;
        }
    }

    private static LlmProviderSettings BuildLlmSettings(
        string providerArg,
        string? endpointArg,
        string? modelArg,
        string? apiKeyArg,
        int maxRetries)
    {
        if (providerArg.Equals("mock", StringComparison.OrdinalIgnoreCase))
        {
            var mockSettings = LlmProviderSettings.CreateMockDefault();
            mockSettings.MaxRepairAttempts = maxRetries;
            return mockSettings;
        }

        var isOpenAi = providerArg.Equals("openai", StringComparison.OrdinalIgnoreCase) ||
                       providerArg.Equals("ollama", StringComparison.OrdinalIgnoreCase) ||
                       providerArg.Equals("local", StringComparison.OrdinalIgnoreCase);

        var settings = isOpenAi
            ? LlmProviderSettings.CreateOllamaDefault()
            : LlmProviderSettings.CreateGeminiDefault();

        if (!string.IsNullOrWhiteSpace(endpointArg))
        {
            settings.EndpointUrl = endpointArg;
        }

        if (!string.IsNullOrWhiteSpace(modelArg))
        {
            settings.ModelName = modelArg;
        }

        settings.ApiKey = !string.IsNullOrWhiteSpace(apiKeyArg)
            ? apiKeyArg
            : (isOpenAi
                ? Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? string.Empty
                : Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty);

        settings.MaxRepairAttempts = maxRetries;
        return settings;
    }

    private static bool TryReadArgValue(string[] args, ref int index, string flagName, out string value)
    {
        if (index + 1 >= args.Length)
        {
            Console.Error.WriteLine($"Error: {flagName} requires a value.");
            value = string.Empty;
            return false;
        }

        value = args[++index];
        return true;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: GmToUnity.Cli <path-to-.yyp> [options]");
        Console.WriteLine("Options:");
        Console.WriteLine("  --out, -o <file>         Write ProjectIr JSON to file");
        Console.WriteLine("  --ppu <number>           Pixels Per Unit (default: 32)");
        Console.WriteLine("  --transpile              Run LLM GML->C# transpilation + Roslyn validation loop");
        Console.WriteLine("  --dry-run                Run offline transpilation using Mock LLM provider");
        Console.WriteLine("  --no-room-code           Skip transpiling room/instance creation code");
        Console.WriteLine("  --provider <gemini|openai|mock>  LLM backend (default: gemini)");
        Console.WriteLine("  --endpoint <url>         Custom API base/completions endpoint");
        Console.WriteLine("  --model <name>           Model name (e.g. gemini-2.5-flash, qwen2.5-coder:14b)");
        Console.WriteLine("  --api-key <key>          API key (or set GEMINI_API_KEY / OPENAI_API_KEY)");
        Console.WriteLine("  --max-retries <n>        Max Roslyn self-healing retries (default: 3)");
        Console.WriteLine("  --scripts-out <dir>      Write transpiled .cs files to directory");
        Console.WriteLine("  --unity-managed <dir>    Optional Unity Editor Managed DLL folder for Roslyn");
        Console.WriteLine("  --export-unity <dir>     Export Unity import bundle (IR, Sprites, Scripts, Runtime, Editor)");
        Console.WriteLine("  --no-stubs               Skip placeholder C# stubs for untranspiled objects/scripts");
    }
}
