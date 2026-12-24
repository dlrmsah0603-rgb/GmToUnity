using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class ExtendedResourcesAndSceneExportTests
{
    [Fact]
    public void LoadAndExport_SoundsTilesetsFontsPathsShaders_ParsesAndCopiesAllAssets()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnityExtRes_" + Guid.NewGuid().ToString("N"));
        var exportDir = Path.Combine(Path.GetTempPath(), "GmToUnityExtOut_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempDir, "sprites", "spr_tiles"));
            Directory.CreateDirectory(Path.Combine(tempDir, "sounds", "snd_jump"));
            Directory.CreateDirectory(Path.Combine(tempDir, "sounds", "snd_bgm"));
            Directory.CreateDirectory(Path.Combine(tempDir, "tilesets", "ts_ground"));
            Directory.CreateDirectory(Path.Combine(tempDir, "fonts", "fnt_ui"));
            Directory.CreateDirectory(Path.Combine(tempDir, "paths", "pth_patrol"));
            Directory.CreateDirectory(Path.Combine(tempDir, "shaders", "shd_flash"));
            Directory.CreateDirectory(Path.Combine(tempDir, "rooms", "rm_main"));

            var yypPath = Path.Combine(tempDir, "ExtGame.yyp");
            File.WriteAllText(yypPath, """
            {
              "resources": [
                {"id": {"name": "spr_tiles", "path": "sprites/spr_tiles/spr_tiles.yy"}},
                {"id": {"name": "snd_jump", "path": "sounds/snd_jump/snd_jump.yy"}},
                {"id": {"name": "snd_bgm", "path": "sounds/snd_bgm/snd_bgm.yy"}},
                {"id": {"name": "ts_ground", "path": "tilesets/ts_ground/ts_ground.yy"}},
                {"id": {"name": "fnt_ui", "path": "fonts/fnt_ui/fnt_ui.yy"}},
                {"id": {"name": "pth_patrol", "path": "paths/pth_patrol/pth_patrol.yy"}},
                {"id": {"name": "shd_flash", "path": "shaders/shd_flash/shd_flash.yy"}},
                {"id": {"name": "rm_main", "path": "rooms/rm_main/rm_main.yy"}}
              ],
              "RoomOrderNodes": [
                {"roomId": {"name": "rm_main", "path": "rooms/rm_main/rm_main.yy"}}
              ],
              "resourceVersion": "2.0",
              "name": "ExtGame",
              "resourceType": "GMProject"
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "sprites", "spr_tiles", "spr_tiles.yy"), """
            {
              "width": 64,
              "height": 32,
              "origin": 0,
              "frames": [{"name": "tiles_0", "resourceType": "GMSpriteFrame"}],
              "name": "spr_tiles",
              "resourceType": "GMSprite"
            }
            """);
            File.WriteAllBytes(Path.Combine(tempDir, "sprites", "spr_tiles", "tiles_0.png"), [0x89, 0x50, 0x4E, 0x47]);

            File.WriteAllText(Path.Combine(tempDir, "sounds", "snd_jump", "snd_jump.yy"), """
            {
              "%Name": "snd_jump",
              "soundFile": "snd_jump.wav",
              "volume": 0.85,
              "preload": true,
              "sampleRate": 44100,
              "bitRate": 128,
              "duration": 0.42,
              "audioGroupId": {"name": "audiogroup_sfx", "path": "audiogroups/audiogroup_sfx"},
              "resourceType": "GMSound"
            }
            """);
            File.WriteAllBytes(Path.Combine(tempDir, "sounds", "snd_jump", "snd_jump.wav"), [0x52, 0x49, 0x46, 0x46]);

            // Directory scan fallback when soundFile is omitted
            File.WriteAllText(Path.Combine(tempDir, "sounds", "snd_bgm", "snd_bgm.yy"), """
            {
              "%Name": "snd_bgm",
              "volume": 0.6,
              "preload": false,
              "resourceType": "GMSound"
            }
            """);
            File.WriteAllBytes(Path.Combine(tempDir, "sounds", "snd_bgm", "bgm_theme.ogg"), [0x4F, 0x67, 0x67, 0x53]);

            File.WriteAllText(Path.Combine(tempDir, "tilesets", "ts_ground", "ts_ground.yy"), """
            {
              "%Name": "ts_ground",
              "spriteId": {"name": "spr_tiles", "path": "sprites/spr_tiles/spr_tiles.yy"},
              "tileWidth": 32,
              "tileHeight": 32,
              "tilexoff": 0,
              "tileyoff": 0,
              "tilehsep": 0,
              "tilevsep": 0,
              "tile_count": 2,
              "out_columns": 2,
              "resourceType": "GMTileSet"
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "fonts", "fnt_ui", "fnt_ui.yy"), """
            {
              "%Name": "fnt_ui",
              "fontName": "Arial",
              "size": 16,
              "bold": true,
              "italic": false,
              "usesSDF": true,
              "includeTTF": true,
              "resourceType": "GMFont"
            }
            """);
            File.WriteAllBytes(Path.Combine(tempDir, "fonts", "fnt_ui", "ui.ttf"), [0x00, 0x01, 0x00, 0x00]);

            File.WriteAllText(Path.Combine(tempDir, "paths", "pth_patrol", "pth_patrol.yy"), """
            {
              "%Name": "pth_patrol",
              "kind": 1,
              "closed": true,
              "precision": 4,
              "points": [
                {"x": 0, "y": 0, "speed": 100},
                {"x": 64, "y": 32, "speed": 50}
              ],
              "resourceType": "GMPath"
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "shaders", "shd_flash", "shd_flash.yy"), """
            {
              "%Name": "shd_flash",
              "type": 1,
              "resourceType": "GMShader"
            }
            """);
            File.WriteAllText(Path.Combine(tempDir, "shaders", "shd_flash", "shd_flash.vsh"), "void main() {}");
            File.WriteAllText(Path.Combine(tempDir, "shaders", "shd_flash", "shd_flash.fsh"), "void main() { gl_FragColor = vec4(1.0); }");

            File.WriteAllText(Path.Combine(tempDir, "rooms", "rm_main", "rm_main.yy"), """
            {
              "name": "rm_main",
              "roomSettings": {"Width": 640, "Height": 480, "persistent": false},
              "layers": [
                {
                  "name": "Tiles_Ground",
                  "resourceType": "GMRTileLayer",
                  "depth": 50,
                  "visible": true,
                  "tilesetId": {"name": "ts_ground", "path": "tilesets/ts_ground/ts_ground.yy"},
                  "tiles": {
                    "SerialiseWidth": 2,
                    "SerialiseHeight": 1,
                    "TileSerialiseData": [0, 1]
                  }
                }
              ],
              "resourceType": "GMRoom"
            }
            """);

            var loader = new GmsProjectLoader();
            var ir = loader.Load(yypPath, new ConversionOptions { PixelsPerUnit = 32f });

            Assert.Empty(ir.Warnings);
            Assert.Empty(ir.OtherResources);

            // Sounds
            Assert.Equal(2, ir.Sounds.Count);
            var sndJump = Assert.Single(ir.Sounds, s => s.Name == "snd_jump");
            Assert.Equal("snd_jump.wav", sndJump.SoundFileName);
            Assert.True(sndJump.ExistsOnDisk);
            Assert.Equal(0.85f, sndJump.Volume, precision: 3);
            Assert.Equal("audiogroup_sfx", sndJump.AudioGroupName);

            var sndBgm = Assert.Single(ir.Sounds, s => s.Name == "snd_bgm");
            Assert.Equal("bgm_theme.ogg", sndBgm.SoundFileName);
            Assert.True(sndBgm.ExistsOnDisk);
            Assert.False(sndBgm.Preload);

            // Tilesets
            var tileset = Assert.Single(ir.Tilesets);
            Assert.Equal("ts_ground", tileset.Name);
            Assert.Equal("spr_tiles", tileset.SpriteName);
            Assert.Equal(1.0f, tileset.UnityTileWidth, precision: 4);
            Assert.Equal(1.0f, tileset.UnityTileHeight, precision: 4);

            // Fonts
            var font = Assert.Single(ir.Fonts);
            Assert.Equal("fnt_ui", font.Name);
            Assert.Equal("Arial", font.FontFamily);
            Assert.True(font.Bold);
            Assert.True(font.ExistsOnDisk);

            // Paths
            var path = Assert.Single(ir.Paths);
            Assert.Equal("pth_patrol", path.Name);
            Assert.True(path.Closed);
            Assert.Equal(2, path.Points.Count);
            Assert.Equal(2.0f, path.Points[1].UnityX, precision: 4);
            Assert.Equal(-1.0f, path.Points[1].UnityY, precision: 4);

            // Shaders
            var shader = Assert.Single(ir.Shaders);
            Assert.Equal("shd_flash", shader.Name);
            Assert.Contains("gl_FragColor", shader.FragmentSource);

            // Dependency Graph
            Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Tileset:ts_ground" && e.ToId == "Sprite:spr_tiles" && e.Relation == "UsesSprite");
            Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Room:rm_main" && e.ToId == "Tileset:ts_ground" && e.Relation == "UsesTileset");

            // Unity Package Export
            var exporter = new UnityPackageExporter();
            var exportResult = exporter.Export(ir, exportDir);

            Assert.Empty(exportResult.Warnings);
            Assert.Equal(1, exportResult.SpritesCopied);
            Assert.Equal(2, exportResult.SoundsCopied);
            Assert.Equal(1, exportResult.FontsCopied);
            Assert.Equal(1, exportResult.ShadersExported);
            Assert.Equal(1, exportResult.FallbackShadersGenerated);
            Assert.Equal(6, exportResult.RuntimeFilesWritten);
            Assert.Equal(2, exportResult.EditorFilesWritten);

            Assert.True(File.Exists(Path.Combine(exportDir, "Sounds", "snd_jump", "snd_jump.wav")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Sounds", "snd_bgm", "bgm_theme.ogg")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Fonts", "fnt_ui", "ui.ttf")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Shaders", "shd_flash", "shd_flash.vsh.txt")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Shaders", "shd_flash", "shd_flash.fsh.txt")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Shaders", "shd_flash", "shd_flash.shader")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Runtime", "GmAudioLibrary.cs")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Runtime", "GmPathComponent.cs")));
            Assert.True(File.Exists(Path.Combine(exportDir, "Runtime", "GmAnimCurveAsset.cs")));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            if (Directory.Exists(exportDir)) Directory.Delete(exportDir, recursive: true);
        }
    }

    [Fact]
    public void RoslynValidator_CompilesGeneratedCodeUsingAudioPlaySoundAndPathComponent()
    {
        var validator = new RoslynCSharpValidator();
        var code = """
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjAudioTester : GmBehaviour
                {
                    protected override void OnCreate()
                    {
                        GmRuntime.AudioPlaySound("snd_jump", 0.8f);
                        GmRuntime.AudioStopAll();
                        var clip = GmRuntime.GetSound("snd_jump");
                        if (clip != null)
                        {
                            GmRuntime.AudioPlaySound(GetComponent<AudioSource>(), clip, 1f);
                        }
                    }
                }
            }
            """;

        var result = validator.Validate(code, "ObjAudioTester.cs");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.Message)));
    }
}
