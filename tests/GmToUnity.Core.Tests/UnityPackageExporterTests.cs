using System.Text.Json;
using GmToUnity.Core.Exporting;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class UnityPackageExporterTests
{
    [Fact]
    public void Export_SampleGms2Game_CreatesCompleteBundleWithCompilableScripts()
    {
        var yypPath = FindSampleYypPath();
        var project = new GmsProjectLoader().Load(yypPath);
        var outDir = Path.Combine(Path.GetTempPath(), "GmToUnityExportTest_" + Guid.NewGuid().ToString("N"));

        try
        {
            var exporter = new UnityPackageExporter();
            var result = exporter.Export(project, outDir);

            Assert.Empty(result.Warnings);
            Assert.Equal(3, result.SpritesCopied); // spr_player (2 frames) + spr_wall (1 frame)
            Assert.Equal(4, result.ScriptsWritten); // scr_movement + obj_entity + obj_player + obj_wall
            Assert.Equal(4, result.StubScriptsGenerated);
            Assert.Equal(5, result.RuntimeFilesWritten);
            Assert.Equal(2, result.EditorFilesWritten);

            // Verify exported structure
            Assert.True(File.Exists(Path.Combine(outDir, "project_ir.json")));
            Assert.True(File.Exists(Path.Combine(outDir, "IMPORT_README.txt")));
            Assert.True(File.Exists(Path.Combine(outDir, "Sprites", "spr_player", "frame_0.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Sprites", "spr_player", "frame_1.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Sprites", "spr_wall", "wall_0.png")));
            Assert.True(File.Exists(Path.Combine(outDir, "Runtime", "GmBehaviour.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Runtime", "GmRuntime.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Runtime", "GmAudioLibrary.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Runtime", "GmPathComponent.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Runtime", "GmAnimCurveAsset.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Editor", "GmToUnityIrModels.cs")));
            Assert.True(File.Exists(Path.Combine(outDir, "Editor", "GmToUnityImporter.cs")));

            var scriptFiles = Directory.GetFiles(Path.Combine(outDir, "Scripts"), "*.cs");
            Assert.Equal(4, scriptFiles.Length);

            // Verify every exported script compiles cleanly with Roslyn when combined
            var validator = new RoslynCSharpValidator();
            var sources = scriptFiles
                .Select(p => new SourceFileInput(Path.GetFileName(p), File.ReadAllText(p)))
                .ToList();

            foreach (var src in sources)
            {
                var companions = sources.Where(s => s.FileName != src.FileName).ToList();
                var validation = validator.Validate(src.Code, src.FileName, companions);
                Assert.True(validation.IsValid, $"Script {src.FileName} failed Roslyn validation.");
            }

            // Verify camelCase keys in project_ir.json match Unity JsonUtility DTO expectations
            var irJson = File.ReadAllText(result.ProjectIrJsonPath);
            using var doc = JsonDocument.Parse(irJson);
            var root = doc.RootElement;
            Assert.Equal("SampleGms2Game", root.GetProperty("projectName").GetString());
            Assert.Equal(32, root.GetProperty("options").GetProperty("pixelsPerUnit").GetInt32());
            Assert.True(root.TryGetProperty("sprites", out _));
            Assert.True(root.TryGetProperty("objects", out _));
            Assert.True(root.TryGetProperty("rooms", out _));
            var firstInstance = root.GetProperty("rooms")[0]
                .GetProperty("layers")[0]
                .GetProperty("instances")[0];
            Assert.Equal(4.0, firstInstance.GetProperty("unityX").GetDouble(), precision: 4);
            Assert.Equal(3.0, firstInstance.GetProperty("unityY").GetDouble(), precision: 4);
        }
        finally
        {
            if (Directory.Exists(outDir))
            {
                Directory.Delete(outDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Export_WithNoStubsAndTranspiledCode_WritesOnlyTranspiledScripts()
    {
        var yypPath = FindSampleYypPath();
        var project = new GmsProjectLoader().Load(yypPath);
        var player = Assert.Single(project.Objects, o => o.Name == "obj_player");
        player.GeneratedCSharpCode = """
            using GmToUnity.Runtime;
            namespace GmToUnity.Generated
            {
                public class ObjPlayer : GmBehaviour { }
            }
            """;

        var outDir = Path.Combine(Path.GetTempPath(), "GmToUnityNoStubTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = new UnityPackageExporter().Export(project, outDir, new UnityExportOptions
            {
                IncludeStubScriptsForUntranspiled = false,
                CopySprites = false,
                IncludeUnityBridge = false
            });

            Assert.Equal(1, result.ScriptsWritten);
            Assert.Equal(0, result.StubScriptsGenerated);
            Assert.True(File.Exists(Path.Combine(outDir, "Scripts", "ObjPlayer.cs")));
            Assert.False(Directory.Exists(Path.Combine(outDir, "Runtime")));
            Assert.False(Directory.Exists(Path.Combine(outDir, "Editor")));
        }
        finally
        {
            if (Directory.Exists(outDir))
            {
                Directory.Delete(outDir, recursive: true);
            }
        }
    }

    private static string FindSampleYypPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var slnPath = Path.Combine(dir.FullName, "GmToUnity.sln");
            if (File.Exists(slnPath))
            {
                return Path.Combine(dir.FullName, "samples", "SampleGms2Game", "SampleGms2Game.yyp");
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing GmToUnity.sln.");
    }
}
