using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Exporting;

/// <summary>
/// Packages project_ir.json, Sprites/, Scripts/, Runtime/, and Editor/ into a self-contained
/// Unity import bundle ready to drop under a Unity project's Assets/ folder.
/// </summary>
public sealed class UnityPackageExporter
{
    public UnityExportResult Export(ProjectIr project, string outputDirectory, UnityExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new ArgumentException("Output directory cannot be empty.", nameof(outputDirectory));
        }

        var effectiveOptions = options ?? new UnityExportOptions();
        var fullOutDir = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(fullOutDir);

        var irJsonPath = Path.Combine(fullOutDir, "project_ir.json");
        ProjectIrSerializer.WriteToFile(project, irJsonPath);

        var result = new UnityExportResult
        {
            OutputDirectory = fullOutDir,
            ProjectIrJsonPath = irJsonPath
        };

        if (effectiveOptions.CopySprites)
        {
            ExportSprites(project, fullOutDir, result);
        }

        ExportScripts(project, fullOutDir, effectiveOptions.IncludeStubScriptsForUntranspiled, result);

        if (effectiveOptions.IncludeUnityBridge)
        {
            ExportBridgeSources(fullOutDir, result);
        }

        WriteImportReadme(project, fullOutDir);
        return result;
    }

    private static void ExportSprites(ProjectIr project, string outDir, UnityExportResult result)
    {
        var spritesRoot = Path.Combine(outDir, "Sprites");
        Directory.CreateDirectory(spritesRoot);

        foreach (var sprite in project.Sprites)
        {
            var spriteOutDir = Path.Combine(spritesRoot, sprite.Name);
            Directory.CreateDirectory(spriteOutDir);

            foreach (var frame in sprite.Frames)
            {
                if (string.IsNullOrWhiteSpace(frame.RelativeImagePath))
                {
                    continue;
                }

                var srcPath = Path.GetFullPath(Path.Combine(
                    project.SourceRootDir,
                    frame.RelativeImagePath.Replace('/', Path.DirectorySeparatorChar)));

                if (!File.Exists(srcPath))
                {
                    result.Warnings.Add($"Missing sprite frame PNG for '{sprite.Name}': {srcPath}");
                    continue;
                }

                var destFileName = string.IsNullOrWhiteSpace(frame.FrameId)
                    ? Path.GetFileName(srcPath)
                    : $"{frame.FrameId}.png";
                var destPath = Path.Combine(spriteOutDir, destFileName);
                File.Copy(srcPath, destPath, overwrite: true);
                result.SpritesCopied++;
            }
        }
    }

    private static void ExportScripts(
        ProjectIr project,
        string outDir,
        bool includeStubs,
        UnityExportResult result)
    {
        var scriptsRoot = Path.Combine(outDir, "Scripts");
        Directory.CreateDirectory(scriptsRoot);

        foreach (var script in project.Scripts)
        {
            var code = script.GeneratedCSharpCode;
            var isStub = false;
            if (string.IsNullOrWhiteSpace(code))
            {
                if (!includeStubs)
                {
                    continue;
                }

                code = BuildScriptStub(script);
                isStub = true;
            }

            File.WriteAllText(Path.Combine(scriptsRoot, $"{script.UnityClassName}.cs"), code);
            result.ScriptsWritten++;
            if (isStub)
            {
                result.StubScriptsGenerated++;
            }
        }

        foreach (var obj in project.Objects)
        {
            var code = obj.GeneratedCSharpCode;
            var isStub = false;
            if (string.IsNullOrWhiteSpace(code))
            {
                if (!includeStubs)
                {
                    continue;
                }

                code = BuildObjectStub(obj, project);
                isStub = true;
            }

            File.WriteAllText(Path.Combine(scriptsRoot, $"{obj.UnityClassName}.cs"), code);
            result.ScriptsWritten++;
            if (isStub)
            {
                result.StubScriptsGenerated++;
            }
        }

        foreach (var room in project.Rooms)
        {
            if (string.IsNullOrWhiteSpace(room.GeneratedCreationCodeCSharp))
            {
                continue;
            }

            var className = string.IsNullOrWhiteSpace(room.UnityBootstrapperClassName)
                ? $"{CoordinateConverter.ToPascalCaseIdentifier(room.Name)}RoomBootstrap"
                : room.UnityBootstrapperClassName;
            File.WriteAllText(Path.Combine(scriptsRoot, $"{className}.cs"), room.GeneratedCreationCodeCSharp);
            result.ScriptsWritten++;
        }
    }

    private static void ExportBridgeSources(string outDir, UnityExportResult result)
    {
        var runtimeDir = Path.Combine(outDir, "Runtime");
        Directory.CreateDirectory(runtimeDir);
        foreach (var src in RuntimeSourceProvider.GetAllRuntimeSources())
        {
            File.WriteAllText(Path.Combine(runtimeDir, src.FileName), src.Code);
            result.RuntimeFilesWritten++;
        }

        var editorDir = Path.Combine(outDir, "Editor");
        Directory.CreateDirectory(editorDir);
        foreach (var src in RuntimeSourceProvider.GetAllEditorSources())
        {
            File.WriteAllText(Path.Combine(editorDir, src.FileName), src.Code);
            result.EditorFilesWritten++;
        }
    }

    private static string BuildScriptStub(ScriptIr script) => $$"""
        using UnityEngine;
        using GmToUnity.Runtime;

        namespace GmToUnity.Generated
        {
            /// <summary>
            /// Auto-generated placeholder stub for GMS2 script '{{script.Name}}'.
            /// Run LLM transpilation to populate method bodies.
            /// </summary>
            public static class {{script.UnityClassName}}
            {
            }
        }
        """;

    private static string BuildObjectStub(ObjectIr obj, ProjectIr project)
    {
        var baseClass = "GmBehaviour";
        if (!string.IsNullOrWhiteSpace(obj.ParentObjectName))
        {
            var parentObj = project.Objects.FirstOrDefault(
                o => o.Name.Equals(obj.ParentObjectName, StringComparison.OrdinalIgnoreCase));
            if (parentObj is not null)
            {
                baseClass = parentObj.UnityClassName;
            }
        }

        return $$"""
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                /// <summary>
                /// Auto-generated placeholder stub for GMS2 object '{{obj.Name}}'.
                /// Run LLM transpilation to populate event logic.
                /// </summary>
                public class {{obj.UnityClassName}} : {{baseClass}}
                {
                }
            }
            """;
    }

    private static void WriteImportReadme(ProjectIr project, string outDir)
    {
        var text = $"""
            GmToUnity Export Bundle - {project.ProjectName}
            =============================================
            1. Copy this entire folder into your Unity project's Assets/ directory
               (for example: <UnityProject>/Assets/GmImported/{project.ProjectName}/).
            2. Wait for Unity to finish compiling Scripts/, Runtime/, and Editor/.
            3. In the Unity Editor top menu, click:
               Tools > GmToUnity > Import Bundled project_ir.json
               (or Tools > GmToUnity > Import From project_ir.json... to pick this file).
            4. The importer will configure Sprites (PPU & Pivot), create Prefabs, and generate Scenes.
            """;

        File.WriteAllText(Path.Combine(outDir, "IMPORT_README.txt"), text);
    }
}
