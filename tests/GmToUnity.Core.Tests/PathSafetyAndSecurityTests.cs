using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Security;

namespace GmToUnity.Core.Tests;

public class PathSafetyAndSecurityTests
{
    [Theory]
    [InlineData("../evil")]
    [InlineData("..\\evil")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("C:evil")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData("   ")]
    public void TryValidateSingleSegment_RejectsTraversalAndInvalidSegments(string candidate)
    {
        Assert.False(PathSafety.TryValidateSingleSegment(candidate, out _));
    }

    [Theory]
    [InlineData("spr_player")]
    [InlineData("frame_0.png")]
    [InlineData("Create_0.gml")]
    [InlineData("inst_1234ABCD")]
    public void TryValidateSingleSegment_AcceptsSafeSegments(string candidate)
    {
        Assert.True(PathSafety.TryValidateSingleSegment(candidate, out var valid));
        Assert.Equal(candidate, valid);
    }

    [Fact]
    public void GmsProjectLoader_RejectsMaliciousFrameEventAndInstanceMetadataPaths()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "GmToUnitySecLoader_" + Guid.NewGuid().ToString("N"));
        var projectDir = Path.Combine(tempRoot, "game");
        Directory.CreateDirectory(projectDir);

        try
        {
            // Secret files placed outside the project root that traversal attempts target
            var outsideSecretGml = Path.Combine(tempRoot, "secret.gml");
            File.WriteAllText(outsideSecretGml, "// SECRET_OUTSIDE_CONTENT");
            var outsideSecretPng = Path.Combine(tempRoot, "secret.png");
            File.WriteAllBytes(outsideSecretPng, [0x89, 0x50, 0x4E, 0x47]);

            var spriteDir = Path.Combine(projectDir, "sprites", "spr_bad");
            var objDir = Path.Combine(projectDir, "objects", "obj_bad");
            var roomDir = Path.Combine(projectDir, "rooms", "rm_bad");
            Directory.CreateDirectory(spriteDir);
            Directory.CreateDirectory(objDir);
            Directory.CreateDirectory(roomDir);

            File.WriteAllText(Path.Combine(projectDir, "game.yyp"), """
                {
                  "name": "MaliciousTest",
                  "resourceVersion": "2.0",
                  "resources": [
                    { "id": { "name": "spr_bad", "path": "sprites/spr_bad/spr_bad.yy" } },
                    { "id": { "name": "obj_bad", "path": "objects/obj_bad/obj_bad.yy" } },
                    { "id": { "name": "rm_bad", "path": "rooms/rm_bad/rm_bad.yy" } },
                    { "id": { "name": "escape_res", "path": "../../secret.yy" } }
                  ]
                }
                """);

            File.WriteAllText(Path.Combine(spriteDir, "spr_bad.yy"), """
                {
                  "name": "spr_bad",
                  "width": 32,
                  "height": 32,
                  "frames": [
                    { "name": "../../../secret" }
                  ]
                }
                """);

            File.WriteAllText(Path.Combine(objDir, "obj_bad.yy"), """
                {
                  "name": "obj_bad",
                  "eventList": [
                    {
                      "eventType": 4,
                      "eventNum": 0,
                      "collisionObjectId": { "name": "../../../secret", "path": "objects/secret/secret.yy" }
                    }
                  ]
                }
                """);

            File.WriteAllText(Path.Combine(roomDir, "rm_bad.yy"), """
                {
                  "name": "rm_bad",
                  "creationCodeFile": "../../secret.gml",
                  "roomSettings": { "Width": 640, "Height": 480 },
                  "layers": [
                    {
                      "name": "Instances",
                      "$GMRInstanceLayer": "",
                      "instances": [
                        {
                          "name": "../../../secret",
                          "objectId": { "name": "obj_bad", "path": "objects/obj_bad/obj_bad.yy" },
                          "hasCreationCode": true,
                          "x": 10,
                          "y": 10
                        }
                      ]
                    }
                  ]
                }
                """);

            var ir = new GmsProjectLoader().Load(Path.Combine(projectDir, "game.yyp"));

            var sprite = Assert.Single(ir.Sprites);
            Assert.Empty(sprite.Frames);

            var obj = Assert.Single(ir.Objects);
            Assert.Empty(obj.Events);

            var room = Assert.Single(ir.Rooms);
            Assert.Null(room.CreationCodeGml);
            var inst = Assert.Single(room.Layers[0].Instances);
            Assert.Null(inst.CreationCodeGml);

            Assert.Contains(ir.Warnings, w => w.Contains("outside project root", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ir.Warnings, w => w.Contains("unsafe sprite frame path", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ir.Warnings, w => w.Contains("unsafe event GML filename", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ir.Warnings, w => w.Contains("unsafe room creation code path", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ir.Warnings, w => w.Contains("unsafe instance creation code path", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void UnityPackageExporter_RejectsMaliciousMetadataPaths_AndUsesCleanStagingCommit()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "GmToUnitySecExport_" + Guid.NewGuid().ToString("N"));
        var sourceDir = Path.Combine(tempRoot, "src_game");
        var outDir = Path.Combine(tempRoot, "export_out");
        Directory.CreateDirectory(sourceDir);

        try
        {
            var outsideFile = Path.Combine(tempRoot, "outside.png");
            File.WriteAllBytes(outsideFile, [1, 2, 3, 4]);

            var project = new ProjectIr
            {
                ProjectName = "SecTest",
                SourceRootDir = sourceDir,
                Sprites =
                [
                    new SpriteIr
                    {
                        Name = "../escape_sprite",
                        Frames = [new SpriteFrameIr { FrameId = "f0", RelativeImagePath = "../outside.png" }]
                    },
                    new SpriteIr
                    {
                        Name = "spr_ok",
                        Frames =
                        [
                            new SpriteFrameIr { FrameId = "../escape_frame", RelativeImagePath = "../outside.png" }
                        ]
                    }
                ],
                Objects =
                [
                    new ObjectIr
                    {
                        Name = "obj_evil",
                        UnityClassName = "../../EscapeClass",
                        GeneratedCSharpCode = "namespace GmToUnity.Generated { public class EscapeClass {} }"
                    }
                ]
            };

            // Pre-populate outDir to verify staging swap cleanly replaces existing output
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "stale_file.txt"), "old");

            var exporter = new UnityPackageExporter();
            var result = exporter.Export(project, outDir, new UnityExportOptions
            {
                IncludeUnityBridge = false,
                IncludeStubScriptsForUntranspiled = false
            });

            Assert.Equal(0, result.SpritesCopied);
            Assert.Equal(0, result.ScriptsWritten);
            Assert.Contains(result.Warnings, w => w.Contains("unsafe sprite output directory", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(result.Warnings, w => w.Contains("unsafe sprite frame source path", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(result.Warnings, w => w.Contains("unsafe object script output filename", StringComparison.OrdinalIgnoreCase));

            // Ensure nothing escaped to tempRoot and stale file was cleanly replaced
            Assert.False(Directory.Exists(Path.Combine(tempRoot, "escape_sprite")));
            Assert.False(File.Exists(Path.Combine(tempRoot, "EscapeClass.cs")));
            Assert.False(File.Exists(Path.Combine(outDir, "stale_file.txt")));
            Assert.True(File.Exists(Path.Combine(outDir, "project_ir.json")));

            // Ensure no leftover staging/backup directories remain next to outDir
            var siblings = Directory.GetDirectories(tempRoot);
            Assert.DoesNotContain(siblings, d => d.Contains(".staging_", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(siblings, d => d.Contains(".backup_", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void PathSafety_BlocksEscapingSymlink_WhenSymlinksSupported()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "GmToUnitySecSymlink_" + Guid.NewGuid().ToString("N"));
        var projectDir = Path.Combine(tempRoot, "project");
        var spritesDir = Path.Combine(projectDir, "sprites", "spr_link");
        Directory.CreateDirectory(spritesDir);

        try
        {
            var outsideFile = Path.Combine(tempRoot, "secret_outside.png");
            File.WriteAllBytes(outsideFile, [0x89, 0x50, 0x4E, 0x47]);

            var symlinkPath = Path.Combine(spritesDir, "frame_0.png");
            if (!TryCreateFileSymlink(symlinkPath, outsideFile))
            {
                // Non-elevated Windows without Developer Mode cannot create symlinks; skip symlink-only assertion.
                return;
            }

            Assert.True(PathSafety.IsReparsePoint(symlinkPath));
            Assert.False(PathSafety.TryResolveInsideRoot(projectDir, "sprites/spr_link/frame_0.png", out _));
            Assert.False(PathSafety.IsExistingPathSafeInsideRoot(symlinkPath, projectDir));

            // Exporter must also refuse to copy the escaping symlink
            var outDir = Path.Combine(tempRoot, "out");
            var project = new ProjectIr
            {
                ProjectName = "SymlinkTest",
                SourceRootDir = projectDir,
                Sprites =
                [
                    new SpriteIr
                    {
                        Name = "spr_link",
                        Frames = [new SpriteFrameIr { FrameId = "frame_0", RelativeImagePath = "sprites/spr_link/frame_0.png" }]
                    }
                ]
            };

            var exportResult = new UnityPackageExporter().Export(project, outDir, new UnityExportOptions
            {
                IncludeUnityBridge = false,
                IncludeStubScriptsForUntranspiled = false
            });

            Assert.Equal(0, exportResult.SpritesCopied);
            Assert.Contains(exportResult.Warnings, w => w.Contains("unsafe sprite frame source path", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static bool TryCreateFileSymlink(string linkPath, string targetPath)
    {
        try
        {
            File.CreateSymbolicLink(linkPath, targetPath);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            return false;
        }
    }
}
