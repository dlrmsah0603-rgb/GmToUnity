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
