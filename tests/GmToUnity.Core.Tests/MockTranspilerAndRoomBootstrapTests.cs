using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class MockTranspilerAndRoomBootstrapTests
{
    [Fact]
    public async Task MockLlmTranspiler_TranspileProjectWithRooms_AllPassRoslynAndExportCleanly()
    {
        var yypPath = FindSampleYypPath();
        var project = new GmsProjectLoader().Load(yypPath);

        var settings = LlmProviderSettings.CreateMockDefault();
        var transpiler = LlmTranspilerFactory.Create(settings);
        var validator = new RoslynCSharpValidator();
        var pipeline = new SelfHealingTranspilationPipeline(transpiler, validator);

        var results = await pipeline.TranspileProjectAsync(
            project,
            settings.MaxRepairAttempts,
            includeRoomCreationCode: true);

        Assert.Equal(5, results.Count); // 1 script + 3 objects + 1 room (rm_level1)
        Assert.All(results, r => Assert.True(r.Success, $"{r.ResourceName} failed Roslyn validation."));

        var room = Assert.Single(project.Rooms, r => r.Name == "rm_level1");
        Assert.Equal("RmLevel1RoomBootstrap", room.UnityBootstrapperClassName);
        Assert.False(string.IsNullOrWhiteSpace(room.GeneratedCreationCodeCSharp));
        Assert.Contains("class RmLevel1RoomBootstrap : MonoBehaviour", room.GeneratedCreationCodeCSharp);
        Assert.Contains("RoomCreationCode.gml", room.GeneratedCreationCodeCSharp);
        Assert.Contains("Instance:inst_player (obj_player)", room.GeneratedCreationCodeCSharp);

        var outDir = Path.Combine(Path.GetTempPath(), "GmToUnityMockExportTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            var exportResult = new UnityPackageExporter().Export(project, outDir);

            Assert.Empty(exportResult.Warnings);
            Assert.Equal(5, exportResult.ScriptsWritten);
            Assert.Equal(0, exportResult.StubScriptsGenerated);
            Assert.True(File.Exists(Path.Combine(outDir, "Scripts", "RmLevel1RoomBootstrap.cs")));

            var scriptFiles = Directory.GetFiles(Path.Combine(outDir, "Scripts"), "*.cs");
            Assert.Equal(5, scriptFiles.Length);

            var sources = scriptFiles
                .Select(p => new SourceFileInput(Path.GetFileName(p), File.ReadAllText(p)))
                .ToList();

            foreach (var src in sources)
            {
                var companions = sources.Where(s => s.FileName != src.FileName).ToList();
                var validation = validator.Validate(src.Code, src.FileName, companions);
                Assert.True(validation.IsValid, $"Exported script {src.FileName} failed Roslyn validation.");
            }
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
    public async Task MissingParentObject_FallsBackToGmBehaviourInPipelineAndExporter()
    {
        var project = new ProjectIr
        {
            ProjectName = "MissingParentSample",
            Objects =
            [
                new ObjectIr
                {
                    Name = "obj_orphan",
                    UnityClassName = "ObjOrphan",
                    ParentObjectName = "obj_nonexistent",
                    Events =
                    [
                        new ObjectEventIr
                        {
                            DisplayName = "Create",
                            GmlFileName = "Create_0.gml",
                            GmlCode = "x = 10;"
                        }
                    ]
                }
            ]
        };

        var validator = new RoslynCSharpValidator();

        // 1. Verify exporter stub falls back cleanly to GmBehaviour
        var outDir = Path.Combine(Path.GetTempPath(), "GmToUnityMissingParentTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            var exportResult = new UnityPackageExporter().Export(project, outDir, new UnityExportOptions
            {
                CopySprites = false,
                IncludeUnityBridge = false
            });
            Assert.Equal(1, exportResult.ScriptsWritten);
            Assert.Equal(1, exportResult.StubScriptsGenerated);

            var stubCode = File.ReadAllText(Path.Combine(outDir, "Scripts", "ObjOrphan.cs"));
            Assert.Contains("class ObjOrphan : GmBehaviour", stubCode);
            Assert.True(validator.Validate(stubCode, "ObjOrphan.cs").IsValid);
        }
        finally
        {
            if (Directory.Exists(outDir))
            {
                Directory.Delete(outDir, recursive: true);
            }
        }

        // 2. Verify transpilation pipeline also falls back cleanly to GmBehaviour
        var pipeline = new SelfHealingTranspilationPipeline(new MockLlmTranspiler(), validator);
        var transpileResult = await pipeline.TranspileObjectAsync(project.Objects[0], project);
        Assert.True(transpileResult.Success);
        Assert.Contains("class ObjOrphan : GmBehaviour", transpileResult.CSharpCode);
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
