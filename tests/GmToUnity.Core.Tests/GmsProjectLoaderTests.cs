using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;

namespace GmToUnity.Core.Tests;

public class GmsProjectLoaderTests
{
    [Fact]
    public void Load_SampleGms2Game_ParsesSpritesObjectsRoomsScriptsAndDependencies()
    {
        var yypPath = FindSampleYypPath();
        var loader = new GmsProjectLoader();

        var ir = loader.Load(yypPath, new ConversionOptions { PixelsPerUnit = 32f });

        Assert.Equal("SampleGms2Game", ir.ProjectName);
        Assert.Equal("2.0", ir.GmsResourceVersion);
        Assert.Empty(ir.Warnings);

        // Sprites
        Assert.Equal(2, ir.Sprites.Count);
        var sprPlayer = Assert.Single(ir.Sprites, s => s.Name == "spr_player");
        Assert.Equal(32, sprPlayer.Width);
        Assert.Equal(32, sprPlayer.Height);
        Assert.Equal(0.5f, sprPlayer.PivotX, precision: 4);
        Assert.Equal(0.5f, sprPlayer.PivotY, precision: 4);
        Assert.Equal(2, sprPlayer.Frames.Count);
        Assert.All(sprPlayer.Frames, f => Assert.True(f.ExistsOnDisk));

        // Objects & Events
        Assert.Equal(3, ir.Objects.Count);
        var objPlayer = Assert.Single(ir.Objects, o => o.Name == "obj_player");
        Assert.Equal("ObjPlayer", objPlayer.UnityClassName);
        Assert.Equal("obj_entity", objPlayer.ParentObjectName);
        Assert.Equal("spr_player", objPlayer.SpriteName);
        Assert.Equal(5, objPlayer.Events.Count);
        Assert.Contains(objPlayer.Events, e => e.DisplayName == "Create" && e.GmlCode.Contains("event_inherited()"));
        Assert.Contains(objPlayer.Events, e => e.DisplayName == "Step" && e.GmlCode.Contains("scr_move_and_collide"));
        Assert.Contains(objPlayer.Events, e => e.DisplayName == "Alarm 0" && e.GmlCode.Contains("can_dash = true"));
        Assert.Contains(objPlayer.Events, e => e.DisplayName == "Collision (obj_wall)" && e.CollisionObjectName == "obj_wall");
        Assert.Contains(objPlayer.Events, e => e.DisplayName == "Draw" && e.GmlCode.Contains("draw_self()"));

        // Rooms & Coordinate Conversion
        var room = Assert.Single(ir.Rooms);
        Assert.Equal("rm_level1", room.Name);
        Assert.Equal(640, room.Width);
        Assert.Equal(480, room.Height);
        Assert.Equal(20f, room.UnityWidth, precision: 4);
        Assert.Equal(15f, room.UnityHeight, precision: 4);
        Assert.NotNull(room.CreationCodeGml);
        Assert.Contains("global.score = 0", room.CreationCodeGml);

        var instancesLayer = Assert.Single(room.Layers, l => l.Name == "Instances");
        Assert.Equal(0, instancesLayer.SortingOrder);
        var playerInst = Assert.Single(instancesLayer.Instances, i => i.ObjectName == "obj_player");
        Assert.Equal(4.0f, playerInst.UnityX, precision: 4);
        Assert.Equal(3.0f, playerInst.UnityY, precision: 4);
        Assert.True(playerInst.HasCreationCode);
        Assert.Contains("move_speed = 6", playerInst.CreationCodeGml);

        var bgLayer = Assert.Single(room.Layers, l => l.Name == "Background");
        Assert.Equal(-100, bgLayer.SortingOrder);

        // Scripts & Other Stubs
        var script = Assert.Single(ir.Scripts);
        Assert.Equal("scr_movement", script.Name);
        Assert.Contains("function scr_move_and_collide", script.GmlCode);

        var soundStub = Assert.Single(ir.OtherResources);
        Assert.Equal("snd_jump", soundStub.Name);
        Assert.Equal("Sound", soundStub.ResourceKind);

        // Dependency graph
        Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Object:obj_player" && e.ToId == "Object:obj_entity" && e.Relation == "InheritsFrom");
        Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Object:obj_player" && e.ToId == "Sprite:spr_player" && e.Relation == "UsesSprite");
        Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Object:obj_player" && e.ToId == "Object:obj_wall" && e.Relation == "CollidesWith");
        Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Room:rm_level1" && e.ToId == "Object:obj_player" && e.Relation == "ContainsInstance");

        // Serialization round-trip
        var json = ProjectIrSerializer.Serialize(ir);
        var roundTripped = ProjectIrSerializer.Deserialize(json);
        Assert.Equal(ir.ProjectName, roundTripped.ProjectName);
        Assert.Equal(ir.Objects.Count, roundTripped.Objects.Count);
        Assert.Equal(ir.Rooms.Count, roundTripped.Rooms.Count);
    }

    [Fact]
    public void Load_LegacyGms23FormatWithCommentsAndTrailingCommas_ParsesCorrectly()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnityTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempDir, "sprites", "spr_hero"));
            Directory.CreateDirectory(Path.Combine(tempDir, "objects", "obj_hero"));
            Directory.CreateDirectory(Path.Combine(tempDir, "rooms", "rm_start"));

            var yypPath = Path.Combine(tempDir, "LegacyGame.yyp");
            File.WriteAllText(yypPath, """
            {
              // GMS 2.3 style project
              "resources": [
                {"id": {"name": "spr_hero", "path": "sprites/spr_hero/spr_hero.yy"}, "order": 0,},
                {"id": {"name": "obj_hero", "path": "objects/obj_hero/obj_hero.yy"}, "order": 1,},
                {"id": {"name": "rm_start", "path": "rooms/rm_start/rm_start.yy"}, "order": 2,},
              ],
              "RoomOrderNodes": [
                {"roomId": {"name": "rm_start", "path": "rooms/rm_start/rm_start.yy"},},
              ],
              "resourceVersion": "1.6",
              "name": "LegacyGame",
              "resourceType": "GMProject",
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "sprites", "spr_hero", "spr_hero.yy"), """
            {
              "width": 64,
              "height": 64,
              "origin": 9,
              "xorig": 16,
              "yorig": 48,
              "frames": [],
              "resourceVersion": "1.0",
              "name": "spr_hero",
              "resourceType": "GMSprite",
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_hero", "obj_hero.yy"), """
            {
              "spriteId": {"name": "spr_hero", "path": "sprites/spr_hero/spr_hero.yy"},
              "solid": false,
              "visible": true,
              "persistent": true,
              "eventList": [
                {"eventType": 0, "eventNum": 0, "collisionObjectId": null, "isDnD": false,},
              ],
              "resourceVersion": "1.0",
              "name": "obj_hero",
              "resourceType": "GMObject",
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_hero", "Create_0.gml"), "speed = 2;\n");

            File.WriteAllText(Path.Combine(tempDir, "rooms", "rm_start", "rm_start.yy"), """
            {
              "roomSettings": {"Width": 800, "Height": 640, "persistent": false},
              "layers": [
                {
                  "name": "Instances",
                  "resourceType": "GMRInstanceLayer",
                  "depth": 0,
                  "visible": true,
                  "instances": [
                    {
                      "name": "inst_hero",
                      "objectId": {"name": "obj_hero", "path": "objects/obj_hero/obj_hero.yy"},
                      "x": 64,
                      "y": 512,
                      "scaleX": 1,
                      "scaleY": 1,
                      "rotation": 0,
                      "colour": 4294967295,
                      "hasCreationCode": false,
                    },
                  ],
                },
              ],
              "resourceVersion": "1.0",
              "name": "rm_start",
              "resourceType": "GMRoom",
            }
            """);

            var ir = new GmsProjectLoader().Load(yypPath, new ConversionOptions { PixelsPerUnit = 32f });

            Assert.Equal("LegacyGame", ir.ProjectName);
            Assert.Equal("1.6", ir.GmsResourceVersion);
            Assert.Empty(ir.Warnings);

            var sprite = Assert.Single(ir.Sprites);
            Assert.Equal(0.25f, sprite.PivotX, precision: 4);
            Assert.Equal(0.25f, sprite.PivotY, precision: 4); // 1 - (48 / 64) = 0.25

            var obj = Assert.Single(ir.Objects);
            Assert.True(obj.Persistent);
            var ev = Assert.Single(obj.Events);
            Assert.Equal("speed = 2;\n", ev.GmlCode);

            var room = Assert.Single(ir.Rooms);
            var inst = Assert.Single(room.Layers[0].Instances);
            Assert.Equal(2.0f, inst.UnityX, precision: 4);
            Assert.Equal(4.0f, inst.UnityY, precision: 4); // (640 - 512) / 32 = 4.0
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_RoomWithTileBackgroundAssetAndFolderLayers_ParsesAllAndDefendsMissingFields()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnityLayersTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempDir, "sprites", "spr_bg"));
            Directory.CreateDirectory(Path.Combine(tempDir, "sprites", "spr_prop"));
            Directory.CreateDirectory(Path.Combine(tempDir, "tilesets", "ts_ground"));
            Directory.CreateDirectory(Path.Combine(tempDir, "objects", "obj_actor"));
            Directory.CreateDirectory(Path.Combine(tempDir, "rooms", "rm_layers"));

            var yypPath = Path.Combine(tempDir, "LayerGame.yyp");
            File.WriteAllText(yypPath, """
            {
              "resources": [
                {"id": {"name": "spr_bg", "path": "sprites/spr_bg/spr_bg.yy"}},
                {"id": {"name": "spr_prop", "path": "sprites/spr_prop/spr_prop.yy"}},
                {"id": {"name": "ts_ground", "path": "tilesets/ts_ground/ts_ground.yy"}},
                {"id": {"name": "obj_actor", "path": "objects/obj_actor/obj_actor.yy"}},
                {"id": {"name": "rm_layers", "path": "rooms/rm_layers/rm_layers.yy"}},
              ],
              "RoomOrderNodes": [
                {"roomId": {"name": "rm_layers", "path": "rooms/rm_layers/rm_layers.yy"}},
              ],
              "resourceVersion": "2.0",
              "$GMProject": "",
              "%Name": "LayerGame",
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "sprites", "spr_bg", "spr_bg.yy"), """
            { "width": 64, "height": 64, "frames": [], "%Name": "spr_bg", "$GMSprite": "" }
            """);
            File.WriteAllText(Path.Combine(tempDir, "sprites", "spr_prop", "spr_prop.yy"), """
            { "width": 32, "height": 32, "frames": [], "%Name": "spr_prop", "$GMSprite": "" }
            """);
            File.WriteAllText(Path.Combine(tempDir, "tilesets", "ts_ground", "ts_ground.yy"), """
            { "%Name": "ts_ground", "$GMTileSet": "" }
            """);
            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_actor", "obj_actor.yy"), """
            { "spriteId": null, "eventList": [], "%Name": "obj_actor", "$GMObject": "" }
            """);

            File.WriteAllText(Path.Combine(tempDir, "rooms", "rm_layers", "rm_layers.yy"), """
            {
              "roomSettings": {"Width": 640, "Height": 480, "persistent": false},
              "layers": [
                {
                  "name": "Tiles_Main",
                  "resourceType": "GMRTileLayer",
                  "depth": 50,
                  "visible": true,
                  "x": 32,
                  "y": 64,
                  "tilesetId": {"name": "ts_ground", "path": "tilesets/ts_ground/ts_ground.yy"},
                  "tiles": {
                    "SerialiseWidth": 3,
                    "SerialiseHeight": 2,
                    "TileSerialiseData": [0, 1, 2147483649, 2, 0, 5],
                    "TileDataFormat": 1
                  },
                },
                {
                  "name": "Tiles_Empty",
                  "resourceType": "GMRTileLayer",
                  "depth": 60,
                  "visible": false,
                  "tilesetId": null,
                  "tiles": null,
                },
                {
                  "name": "Bg_Sky",
                  "resourceType": "GMRBackgroundLayer",
                  "depth": 200,
                  "visible": true,
                  "spriteId": {"name": "spr_bg", "path": "sprites/spr_bg/spr_bg.yy"},
                  "colour": 4280295456,
                  "htiled": true,
                  "vtiled": false,
                  "stretch": false,
                  "hspeed": -1.5,
                  "vspeed": 0.5,
                  "x": 10,
                  "y": 20,
                  "animationFPS": 24,
                  "animationSpeedType": 1,
                },
                {
                  "name": "Bg_Minimal",
                  "resourceType": "GMRBackgroundLayer",
                  "depth": 300,
                  "spriteId": null,
                },
                {
                  "name": "Assets_Decor",
                  "resourceType": "GMRAssetLayer",
                  "depth": 10,
                  "visible": true,
                  "assets": [
                    {
                      "%Name": "graphic_tree",
                      "$GMRSpriteGraphic": "",
                      "spriteId": {"name": "spr_prop", "path": "sprites/spr_prop/spr_prop.yy"},
                      "x": 160,
                      "y": 320,
                      "scaleX": 2.0,
                      "scaleY": 1.5,
                      "rotation": 15.0,
                      "colour": 4294967295,
                      "headPosition": 1.0,
                      "animationSpeed": 0.5,
                    },
                    {
                      "name": "graphic_missing_sprite",
                      "spriteId": null,
                      "colour": null,
                      "x": 64,
                      "y": 128,
                    },
                  ],
                },
                {
                  "name": "Folder_Actors",
                  "resourceType": "GMRFolderLayer",
                  "depth": 0,
                  "layers": [
                    {
                      "name": "Nested_Instances",
                      "resourceType": "GMRInstanceLayer",
                      "depth": 0,
                      "visible": true,
                      "instances": [
                        {
                          "name": "inst_nested",
                          "objectId": {"name": "obj_actor", "path": "objects/obj_actor/obj_actor.yy"},
                          "x": 128,
                          "y": 256,
                          "colour": null,
                        },
                      ],
                    },
                  ],
                },
              ],
              "%Name": "rm_layers",
              "$GMRoom": "",
            }
            """);

            var ir = new GmsProjectLoader().Load(yypPath, new ConversionOptions { PixelsPerUnit = 32f });

            Assert.Empty(ir.Warnings);
            var room = Assert.Single(ir.Rooms);

            var tilesMain = Assert.Single(room.Layers, l => l.Name == "Tiles_Main");
            Assert.NotNull(tilesMain.TileMap);
            Assert.Equal("ts_ground", tilesMain.TileMap!.TilesetName);
            Assert.Equal(3, tilesMain.TileMap.GridWidth);
            Assert.Equal(2, tilesMain.TileMap.GridHeight);
            Assert.Equal(1, tilesMain.TileMap.TileDataFormat);
            Assert.Equal(6, tilesMain.TileMap.TileData.Count);
            Assert.Equal(2147483649L, tilesMain.TileMap.TileData[2]);
            Assert.Equal(1.0f, tilesMain.TileMap.UnityOffsetX, precision: 4);
            Assert.Equal((480f - 64f) / 32f, tilesMain.TileMap.UnityOffsetY, precision: 4);

            var tilesEmpty = Assert.Single(room.Layers, l => l.Name == "Tiles_Empty");
            Assert.NotNull(tilesEmpty.TileMap);
            Assert.Null(tilesEmpty.TileMap!.TilesetName);
            Assert.Equal(0, tilesEmpty.TileMap.GridWidth);
            Assert.Empty(tilesEmpty.TileMap.TileData);

            var bgSky = Assert.Single(room.Layers, l => l.Name == "Bg_Sky");
            Assert.NotNull(bgSky.Background);
            Assert.Equal("spr_bg", bgSky.Background!.SpriteName);
            Assert.True(bgSky.Background.HTiled);
            Assert.False(bgSky.Background.VTiled);
            Assert.False(bgSky.Background.Stretch);
            Assert.Equal(-1.5f, bgSky.Background.HSpeed, precision: 4);
            Assert.Equal(0.5f, bgSky.Background.VSpeed, precision: 4);
            Assert.Equal(24f, bgSky.Background.AnimationFps, precision: 4);
            Assert.Equal(1, bgSky.Background.AnimationSpeedType);

            var bgMinimal = Assert.Single(room.Layers, l => l.Name == "Bg_Minimal");
            Assert.NotNull(bgMinimal.Background);
            Assert.Null(bgMinimal.Background!.SpriteName);
            Assert.Null(bgMinimal.Background.Color);

            var assetsLayer = Assert.Single(room.Layers, l => l.Name == "Assets_Decor");
            Assert.Equal(2, assetsLayer.Assets.Count);
            var tree = assetsLayer.Assets[0];
            Assert.Equal("graphic_tree", tree.Name);
            Assert.Equal("GMRSpriteGraphic", tree.AssetType);
            Assert.Equal("spr_prop", tree.SpriteName);
            Assert.Equal(5.0f, tree.UnityX, precision: 4);
            Assert.Equal(5.0f, tree.UnityY, precision: 4); // (480 - 320) / 32
            Assert.Equal(2.0f, tree.ScaleX, precision: 4);
            Assert.Equal(1.5f, tree.ScaleY, precision: 4);
            Assert.Equal(15.0f, tree.Rotation, precision: 4);
            var missingSpriteAsset = assetsLayer.Assets[1];
            Assert.Null(missingSpriteAsset.SpriteName);
            Assert.Equal("#FFFFFFFF", missingSpriteAsset.Color.Hex);

            var nestedLayer = Assert.Single(room.Layers, l => l.Name == "Nested_Instances");
            var nestedInst = Assert.Single(nestedLayer.Instances);
            Assert.Equal("inst_nested", nestedInst.InstanceName);
            Assert.Equal("#FFFFFFFF", nestedInst.Color.Hex);

            // Dependency edges
            Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Room:rm_layers" && e.ToId == "Tileset:ts_ground" && e.Relation == "UsesTileset");
            Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Room:rm_layers" && e.ToId == "Sprite:spr_bg" && e.Relation == "UsesBackgroundSprite");
            Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Room:rm_layers" && e.ToId == "Sprite:spr_prop" && e.Relation == "UsesAssetSprite");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_MultiFrameSprite_ConvertsOriginPivotAndBboxColliderAccuratelyAcrossPpu()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnitySpritePpuTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            var multiDir = Path.Combine(tempDir, "sprites", "spr_multi");
            var defaultBboxDir = Path.Combine(tempDir, "sprites", "spr_default_bbox");
            Directory.CreateDirectory(multiDir);
            Directory.CreateDirectory(defaultBboxDir);

            // Create 3 of 4 frame PNGs (leave f3 missing to test warning)
            File.WriteAllBytes(Path.Combine(multiDir, "f0.png"), [0x89, 0x50, 0x4E, 0x47]);
            File.WriteAllBytes(Path.Combine(multiDir, "f1.png"), [0x89, 0x50, 0x4E, 0x47]);
            File.WriteAllBytes(Path.Combine(multiDir, "f2.png"), [0x89, 0x50, 0x4E, 0x47]);

            var yypPath = Path.Combine(tempDir, "SpriteTest.yyp");
            File.WriteAllText(yypPath, """
            {
              "resources": [
                {"id": {"name": "spr_multi", "path": "sprites/spr_multi/spr_multi.yy"}},
                {"id": {"name": "spr_default_bbox", "path": "sprites/spr_default_bbox/spr_default_bbox.yy"}},
              ],
              "RoomOrderNodes": [],
              "resourceVersion": "2.0",
              "name": "SpriteTest",
            }
            """);

            File.WriteAllText(Path.Combine(multiDir, "spr_multi.yy"), """
            {
              "width": 64,
              "height": 48,
              "bboxMode": 2,
              "bbox_left": 8,
              "bbox_right": 55,
              "bbox_top": 6,
              "bbox_bottom": 45,
              "collisionKind": 1,
              "sequence": { "xorigin": 20, "yorigin": 36, "playbackSpeed": 12, "playbackSpeedType": 0, "length": 4 },
              "frames": [
                {"name": "f0"},
                {"%Name": "f1"},
                {"name": "f2"},
                {"name": "f3"},
              ],
              "name": "spr_multi",
            }
            """);

            File.WriteAllText(Path.Combine(defaultBboxDir, "spr_default_bbox.yy"), """
            {
              "width": 32,
              "height": 16,
              "origin": 4,
              "frames": [],
              "name": "spr_default_bbox",
            }
            """);

            var loader = new GmsProjectLoader();
            foreach (var ppu in new[] { 16f, 32f })
            {
                var ir = loader.Load(yypPath, new ConversionOptions { PixelsPerUnit = ppu });

                Assert.Single(ir.Warnings, w => w.Contains("f3.png"));

                var multi = Assert.Single(ir.Sprites, s => s.Name == "spr_multi");
                Assert.Equal(4, multi.Frames.Count);
                Assert.Equal(3, multi.Frames.Count(f => f.ExistsOnDisk));
                Assert.False(multi.Frames[3].ExistsOnDisk);
                Assert.Equal(64f / ppu, multi.UnityWidth, precision: 4);
                Assert.Equal(48f / ppu, multi.UnityHeight, precision: 4);
                Assert.Equal(20f, multi.OriginX, precision: 4);
                Assert.Equal(36f, multi.OriginY, precision: 4);
                Assert.Equal(20f / 64f, multi.PivotX, precision: 4);
                Assert.Equal(1f - (36f / 48f), multi.PivotY, precision: 4);
                Assert.Equal(48f / ppu, multi.ColliderSizeX, precision: 4);
                Assert.Equal(40f / ppu, multi.ColliderSizeY, precision: 4);
                Assert.Equal(12f / ppu, multi.ColliderOffsetX, precision: 4);
                Assert.Equal(10f / ppu, multi.ColliderOffsetY, precision: 4);

                var def = Assert.Single(ir.Sprites, s => s.Name == "spr_default_bbox");
                Assert.Equal(0, def.BboxLeft);
                Assert.Equal(31, def.BboxRight);
                Assert.Equal(0, def.BboxTop);
                Assert.Equal(15, def.BboxBottom);
                Assert.Equal(0.5f, def.PivotX, precision: 4);
                Assert.Equal(0.5f, def.PivotY, precision: 4);
                Assert.Equal(0f, def.ColliderOffsetX, precision: 4);
                Assert.Equal(0f, def.ColliderOffsetY, precision: 4);
                Assert.Equal(32f / ppu, def.ColliderSizeX, precision: 4);
                Assert.Equal(16f / ppu, def.ColliderSizeY, precision: 4);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_TrailingCommasNullReferencesEmptyEventsAndMalformedYy_HandledSafely()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnityEdgeCases_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempDir, "sprites", "spr_nullframes"));
            Directory.CreateDirectory(Path.Combine(tempDir, "objects", "obj_nullrefs"));
            Directory.CreateDirectory(Path.Combine(tempDir, "objects", "obj_corrupt"));

            var yypPath = Path.Combine(tempDir, "EdgeCaseGame.yyp");
            File.WriteAllText(yypPath, """
            {
              // Trailing commas and null entry
              "resources": [
                null,
                {"id": {"name": "spr_nullframes", "path": "sprites/spr_nullframes/spr_nullframes.yy"},},
                {"id": {"name": "obj_nullrefs", "path": "objects/obj_nullrefs/obj_nullrefs.yy"},},
                {"id": {"name": "obj_corrupt", "path": "objects/obj_corrupt/obj_corrupt.yy"},},
              ],
              "RoomOrderNodes": null,
              "resourceVersion": "2.0",
              "name": "EdgeCaseGame",
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "sprites", "spr_nullframes", "spr_nullframes.yy"), """
            {
              "width": 16,
              "height": 16,
              "frames": null,
              "name": "spr_nullframes",
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_nullrefs", "obj_nullrefs.yy"), """
            {
              "spriteId": null,
              "spriteMaskId": null,
              "parentObjectId": null,
              "properties": null,
              "eventList": [
                {"eventType": 0, "eventNum": 0, "collisionObjectId": null,},
                {"eventType": 3, "eventNum": 0, "collisionObjectId": null,},
                {"eventType": 4, "eventNum": 0, "collisionObjectId": null,},
              ],
              "name": "obj_nullrefs",
            }
            """);

            // Empty and whitespace-only event files
            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_nullrefs", "Create_0.gml"), string.Empty);
            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_nullrefs", "Step_0.gml"), "   \r\n  ");
            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_nullrefs", "Collision_0.gml"), string.Empty);

            // Corrupt JSON object file
            File.WriteAllText(Path.Combine(tempDir, "objects", "obj_corrupt", "obj_corrupt.yy"), "{ not valid json !!!");

            var ir = new GmsProjectLoader().Load(yypPath);

            var sprite = Assert.Single(ir.Sprites);
            Assert.Equal("spr_nullframes", sprite.Name);
            Assert.Empty(sprite.Frames);

            var obj = Assert.Single(ir.Objects);
            Assert.Equal("obj_nullrefs", obj.Name);
            Assert.Null(obj.SpriteName);
            Assert.Null(obj.SpriteMaskName);
            Assert.Null(obj.ParentObjectName);
            Assert.Equal(3, obj.Events.Count);
            Assert.Equal(string.Empty, obj.Events.Single(e => e.DisplayName == "Create").GmlCode);
            Assert.DoesNotContain(ir.Warnings, w => w.Contains("Missing event GML file"));

            // Warnings contain the null resource entry and malformed JSON file without crashing load
            Assert.Contains(ir.Warnings, w => w.Contains("null resource entry"));
            Assert.Contains(ir.Warnings, w => w.Contains("Malformed JSON") && w.Contains("obj_corrupt"));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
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
