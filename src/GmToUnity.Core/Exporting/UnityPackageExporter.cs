using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Security;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Exporting;

/// <summary>
/// Packages project_ir.json, Sprites/, Scripts/, Runtime/, and Editor/ into a self-contained
/// Unity import bundle ready to drop under a Unity project's Assets/ folder.
/// Writes into an isolated staging directory, verifies containment, and commits atomically.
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
        var fullOutDir = Path.GetFullPath(outputDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.IsNullOrWhiteSpace(fullOutDir))
        {
            throw new ArgumentException("Output directory path is invalid.", nameof(outputDirectory));
        }

        if (PathSafety.IsReparsePoint(fullOutDir))
        {
            throw new IOException($"Refusing to export into a symlink or reparse point directory: {fullOutDir}");
        }

        var parentDir = Path.GetDirectoryName(fullOutDir)
            ?? throw new InvalidOperationException($"Cannot determine parent directory for export target: {fullOutDir}");
        Directory.CreateDirectory(parentDir);

        var targetName = Path.GetFileName(fullOutDir);
        var stagingDir = Path.Combine(parentDir, $".{targetName}.staging_{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDir);

        var committed = false;
        try
        {
            var stagedIrJsonPath = Path.Combine(stagingDir, "project_ir.json");
            ProjectIrSerializer.WriteToFile(project, stagedIrJsonPath);

            var result = new UnityExportResult
            {
                OutputDirectory = fullOutDir,
                ProjectIrJsonPath = Path.Combine(fullOutDir, "project_ir.json")
            };

            if (effectiveOptions.CopySprites)
            {
                ExportSprites(project, stagingDir, result);
            }

            if (effectiveOptions.CopySounds)
            {
                ExportSounds(project, stagingDir, result);
            }

            if (effectiveOptions.CopyFonts)
            {
                ExportFonts(project, stagingDir, result);
            }

            if (effectiveOptions.ExportShaders)
            {
                ExportShaders(project, stagingDir, result);
            }

            ExportScripts(project, stagingDir, effectiveOptions.IncludeStubScriptsForUntranspiled, result);

            if (effectiveOptions.IncludeUnityBridge)
            {
                ExportBridgeSources(stagingDir, result);
            }

            WriteImportReadme(project, stagingDir);
            VerifyStagingDirectory(stagingDir);
            CommitStagingDirectory(stagingDir, fullOutDir);
            committed = true;

            return result;
        }
        finally
        {
            if (!committed && Directory.Exists(stagingDir))
            {
                try
                {
                    Directory.Delete(stagingDir, recursive: true);
                }
                catch
                {
                    // Best-effort cleanup of failed staging directory.
                }
            }
        }
    }

    private static void ExportSprites(ProjectIr project, string outDir, UnityExportResult result)
    {
        var spritesRoot = Path.Combine(outDir, "Sprites");
        Directory.CreateDirectory(spritesRoot);

        foreach (var sprite in project.Sprites)
        {
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(spritesRoot, sprite.Name, out var spriteOutDir))
            {
                result.Warnings.Add($"Skipped unsafe sprite output directory name: '{sprite.Name}'.");
                continue;
            }

            Directory.CreateDirectory(spriteOutDir);

            foreach (var frame in sprite.Frames)
            {
                if (string.IsNullOrWhiteSpace(frame.RelativeImagePath))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(project.SourceRootDir) ||
                    !PathSafety.TryResolveInsideRoot(project.SourceRootDir, frame.RelativeImagePath, out var srcPath))
                {
                    result.Warnings.Add($"Skipped unsafe sprite frame source path for '{sprite.Name}': '{frame.RelativeImagePath}'.");
                    continue;
                }

                if (!File.Exists(srcPath))
                {
                    result.Warnings.Add($"Missing sprite frame PNG for '{sprite.Name}': {srcPath}");
                    continue;
                }

                var destFileName = string.IsNullOrWhiteSpace(frame.FrameId)
                    ? Path.GetFileName(srcPath)
                    : $"{frame.FrameId}.png";

                if (!PathSafety.TryResolveSingleSegmentInsideRoot(spriteOutDir, destFileName, out var destPath))
                {
                    result.Warnings.Add($"Skipped unsafe sprite frame output filename for '{sprite.Name}': '{destFileName}'.");
                    continue;
                }

                File.Copy(srcPath, destPath, overwrite: true);
                result.SpritesCopied++;
            }
        }
    }

    private static void ExportSounds(ProjectIr project, string outDir, UnityExportResult result)
    {
        if (project.Sounds.Count == 0)
        {
            return;
        }

        var soundsRoot = Path.Combine(outDir, "Sounds");
        Directory.CreateDirectory(soundsRoot);

        foreach (var sound in project.Sounds)
        {
            if (string.IsNullOrWhiteSpace(sound.RelativeAudioPath))
            {
                continue;
            }

            if (!PathSafety.TryResolveSingleSegmentInsideRoot(soundsRoot, sound.Name, out var soundOutDir))
            {
                result.Warnings.Add($"Skipped unsafe sound output directory name: '{sound.Name}'.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(project.SourceRootDir) ||
                !PathSafety.TryResolveInsideRoot(project.SourceRootDir, sound.RelativeAudioPath, out var srcPath))
            {
                result.Warnings.Add($"Skipped unsafe sound source path for '{sound.Name}': '{sound.RelativeAudioPath}'.");
                continue;
            }

            if (!File.Exists(srcPath))
            {
                result.Warnings.Add($"Missing audio file for '{sound.Name}': {srcPath}");
                continue;
            }

            var destFileName = string.IsNullOrWhiteSpace(sound.SoundFileName)
                ? Path.GetFileName(srcPath)
                : sound.SoundFileName;

            if (!PathSafety.TryResolveSingleSegmentInsideRoot(soundOutDir, destFileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe sound output filename for '{sound.Name}': '{destFileName}'.");
                continue;
            }

            Directory.CreateDirectory(soundOutDir);
            File.Copy(srcPath, destPath, overwrite: true);
            result.SoundsCopied++;
        }
    }

    private static void ExportFonts(ProjectIr project, string outDir, UnityExportResult result)
    {
        if (project.Fonts.Count == 0)
        {
            return;
        }

        var fontsRoot = Path.Combine(outDir, "Fonts");
        var createdRoot = false;

        foreach (var font in project.Fonts)
        {
            if (string.IsNullOrWhiteSpace(font.RelativeTtfPath))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(project.SourceRootDir) ||
                !PathSafety.TryResolveInsideRoot(project.SourceRootDir, font.RelativeTtfPath, out var srcPath))
            {
                result.Warnings.Add($"Skipped unsafe font source path for '{font.Name}': '{font.RelativeTtfPath}'.");
                continue;
            }

            if (!File.Exists(srcPath))
            {
                continue;
            }

            if (!createdRoot)
            {
                Directory.CreateDirectory(fontsRoot);
                createdRoot = true;
            }

            if (!PathSafety.TryResolveSingleSegmentInsideRoot(fontsRoot, font.Name, out var fontOutDir))
            {
                result.Warnings.Add($"Skipped unsafe font output directory name: '{font.Name}'.");
                continue;
            }

            var destFileName = Path.GetFileName(srcPath);
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(fontOutDir, destFileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe font output filename for '{font.Name}': '{destFileName}'.");
                continue;
            }

            Directory.CreateDirectory(fontOutDir);
            File.Copy(srcPath, destPath, overwrite: true);
            result.FontsCopied++;
        }
    }

    private static void ExportShaders(ProjectIr project, string outDir, UnityExportResult result)
    {
        if (project.Shaders.Count == 0)
        {
            return;
        }

        var shadersRoot = Path.Combine(outDir, "Shaders");
        var createdRoot = false;

        foreach (var shader in project.Shaders)
        {
            var hasVertex = !string.IsNullOrWhiteSpace(shader.VertexSource);
            var hasFragment = !string.IsNullOrWhiteSpace(shader.FragmentSource);
            var hasGenerated = !string.IsNullOrWhiteSpace(shader.GeneratedUnityShaderCode);

            if (!createdRoot)
            {
                Directory.CreateDirectory(shadersRoot);
                createdRoot = true;
            }

            if (!PathSafety.TryResolveSingleSegmentInsideRoot(shadersRoot, shader.Name, out var shaderOutDir))
            {
                result.Warnings.Add($"Skipped unsafe shader output directory name: '{shader.Name}'.");
                continue;
            }

            Directory.CreateDirectory(shaderOutDir);
            var exportedAny = false;

            if (hasVertex && PathSafety.TryResolveSingleSegmentInsideRoot(shaderOutDir, $"{shader.Name}.vsh.txt", out var vshPath))
            {
                File.WriteAllText(vshPath, shader.VertexSource);
                exportedAny = true;
            }

            if (hasFragment && PathSafety.TryResolveSingleSegmentInsideRoot(shaderOutDir, $"{shader.Name}.fsh.txt", out var fshPath))
            {
                File.WriteAllText(fshPath, shader.FragmentSource);
                exportedAny = true;
            }

            if (PathSafety.TryResolveSingleSegmentInsideRoot(shaderOutDir, $"{shader.Name}.shader", out var unityShaderPath))
            {
                string unityShaderCode;
                if (hasGenerated && ShaderStructureValidator.Validate(shader.GeneratedUnityShaderCode).IsValid)
                {
                    unityShaderCode = shader.GeneratedUnityShaderCode!;
                }
                else
                {
                    unityShaderCode = ShaderStubGenerator.BuildFallbackShader(shader);
                    result.FallbackShadersGenerated++;
                }

                File.WriteAllText(unityShaderPath, unityShaderCode);
                exportedAny = true;
            }

            if (exportedAny)
            {
                result.ShadersExported++;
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

            var fileName = $"{script.UnityClassName}.cs";
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(scriptsRoot, fileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe script output filename: '{fileName}'.");
                continue;
            }

            File.WriteAllText(destPath, code);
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

            var fileName = $"{obj.UnityClassName}.cs";
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(scriptsRoot, fileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe object script output filename: '{fileName}'.");
                continue;
            }

            File.WriteAllText(destPath, code);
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

            var fileName = $"{className}.cs";
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(scriptsRoot, fileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe room bootstrapper output filename: '{fileName}'.");
                continue;
            }

            File.WriteAllText(destPath, room.GeneratedCreationCodeCSharp);
            result.ScriptsWritten++;
        }
    }

    private static void ExportBridgeSources(string outDir, UnityExportResult result)
    {
        var runtimeDir = Path.Combine(outDir, "Runtime");
        Directory.CreateDirectory(runtimeDir);
        foreach (var src in RuntimeSourceProvider.GetAllRuntimeSources())
        {
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(runtimeDir, src.FileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe runtime source filename: '{src.FileName}'.");
                continue;
            }

            File.WriteAllText(destPath, src.Code);
            result.RuntimeFilesWritten++;
        }

        var editorDir = Path.Combine(outDir, "Editor");
        Directory.CreateDirectory(editorDir);
        foreach (var src in RuntimeSourceProvider.GetAllEditorSources())
        {
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(editorDir, src.FileName, out var destPath))
            {
                result.Warnings.Add($"Skipped unsafe editor source filename: '{src.FileName}'.");
                continue;
            }

            File.WriteAllText(destPath, src.Code);
            result.EditorFilesWritten++;
        }
    }

    private static void VerifyStagingDirectory(string stagingDir)
    {
        var irPath = Path.Combine(stagingDir, "project_ir.json");
        if (!File.Exists(irPath) || !PathSafety.IsExistingPathSafeInsideRoot(irPath, stagingDir))
        {
            throw new IOException("Staging verification failed: project_ir.json is missing or outside staging root.");
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(stagingDir, "*", SearchOption.AllDirectories))
        {
            if (!PathSafety.IsExistingPathSafeInsideRoot(entry, stagingDir))
            {
                throw new IOException($"Staging verification failed: unsafe entry detected at '{entry}'.");
            }
        }
    }

    private static void CommitStagingDirectory(string stagingDir, string fullOutDir)
    {
        if (!Directory.Exists(fullOutDir))
        {
            Directory.Move(stagingDir, fullOutDir);
            return;
        }

        if (PathSafety.IsReparsePoint(fullOutDir))
        {
            throw new IOException($"Refusing to overwrite symlink or reparse point directory: {fullOutDir}");
        }

        var parentDir = Path.GetDirectoryName(fullOutDir)!;
        var targetName = Path.GetFileName(fullOutDir);
        var backupDir = Path.Combine(parentDir, $".{targetName}.backup_{Guid.NewGuid():N}");

        Directory.Move(fullOutDir, backupDir);
        try
        {
            Directory.Move(stagingDir, fullOutDir);
        }
        catch
        {
            if (!Directory.Exists(fullOutDir) && Directory.Exists(backupDir))
            {
                try
                {
                    Directory.Move(backupDir, fullOutDir);
                }
                catch
                {
                    // Best-effort rollback if move fails.
                }
            }

            throw;
        }

        try
        {
            Directory.Delete(backupDir, recursive: true);
        }
        catch
        {
            // Best-effort cleanup of replaced backup directory.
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
