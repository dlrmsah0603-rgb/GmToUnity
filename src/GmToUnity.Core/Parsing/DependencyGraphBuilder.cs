using GmToUnity.Core.Models.IR;

namespace GmToUnity.Core.Parsing;

/// <summary>
/// Extracts deterministic resource dependency nodes and directed edges from a parsed ProjectIr.
/// </summary>
public static class DependencyGraphBuilder
{
    public static DependencyGraphIr Build(ProjectIr project)
    {
        var graph = new DependencyGraphIr();
        var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var edgeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddNode(string kind, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            var id = $"{kind}:{name}";
            if (nodeIds.Add(id))
            {
                graph.Nodes.Add(new DependencyNodeIr
                {
                    Id = id,
                    Kind = kind,
                    Name = name
                });
            }
        }

        void AddEdge(string fromKind, string fromName, string toKind, string? toName, string relation)
        {
            if (string.IsNullOrWhiteSpace(fromName) || string.IsNullOrWhiteSpace(toName))
            {
                return;
            }

            AddNode(fromKind, fromName);
            AddNode(toKind, toName);

            var fromId = $"{fromKind}:{fromName}";
            var toId = $"{toKind}:{toName}";
            var key = $"{fromId}->{toId}:{relation}";
            if (edgeKeys.Add(key))
            {
                graph.Edges.Add(new DependencyEdgeIr
                {
                    FromId = fromId,
                    ToId = toId,
                    Relation = relation
                });
            }
        }

        foreach (var sprite in project.Sprites)
        {
            AddNode("Sprite", sprite.Name);
        }

        foreach (var script in project.Scripts)
        {
            AddNode("Script", script.Name);
        }

        foreach (var sound in project.Sounds)
        {
            AddNode("Sound", sound.Name);
        }

        foreach (var tileset in project.Tilesets)
        {
            AddNode("Tileset", tileset.Name);
            AddEdge("Tileset", tileset.Name, "Sprite", tileset.SpriteName, "UsesSprite");
        }

        foreach (var font in project.Fonts)
        {
            AddNode("Font", font.Name);
        }

        foreach (var path in project.Paths)
        {
            AddNode("Path", path.Name);
        }

        foreach (var shader in project.Shaders)
        {
            AddNode("Shader", shader.Name);
        }

        foreach (var animCurve in project.AnimCurves)
        {
            AddNode("AnimCurve", animCurve.Name);
        }

        foreach (var sequence in project.Sequences)
        {
            AddNode("Sequence", sequence.Name);
            foreach (var track in sequence.Tracks)
            {
                if (string.IsNullOrWhiteSpace(track.TargetAssetName))
                {
                    continue;
                }

                if (track.TrackType.Equals("GMInstanceTrack", StringComparison.OrdinalIgnoreCase))
                {
                    AddEdge("Sequence", sequence.Name, "Object", track.TargetAssetName, "AnimatesObject");
                }
                else
                {
                    AddEdge("Sequence", sequence.Name, "Sprite", track.TargetAssetName, "AnimatesSprite");
                }
            }
        }

        foreach (var stub in project.OtherResources)
        {
            AddNode(stub.ResourceKind, stub.Name);
        }

        foreach (var obj in project.Objects)
        {
            AddNode("Object", obj.Name);
            AddEdge("Object", obj.Name, "Sprite", obj.SpriteName, "UsesSprite");
            AddEdge("Object", obj.Name, "Sprite", obj.SpriteMaskName, "UsesMaskSprite");
            AddEdge("Object", obj.Name, "Object", obj.ParentObjectName, "InheritsFrom");

            foreach (var ev in obj.Events)
            {
                AddEdge("Object", obj.Name, "Object", ev.CollisionObjectName, "CollidesWith");
            }
        }

        foreach (var room in project.Rooms)
        {
            AddNode("Room", room.Name);
            foreach (var layer in room.Layers)
            {
                AddEdge("Room", room.Name, "Sprite", layer.BackgroundSpriteName, "UsesBackgroundSprite");
                AddEdge("Room", room.Name, "Tileset", layer.TileMap?.TilesetName, "UsesTileset");
                foreach (var asset in layer.Assets)
                {
                    AddEdge("Room", room.Name, "Sprite", asset.SpriteName, "UsesAssetSprite");
                }
                foreach (var inst in layer.Instances)
                {
                    AddEdge("Room", room.Name, "Object", inst.ObjectName, "ContainsInstance");
                }
            }
        }

        return graph;
    }
}
