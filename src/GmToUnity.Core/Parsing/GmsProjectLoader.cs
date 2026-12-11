using System.Text.Json;
using GmToUnity.Core.Models.Gms;
using GmToUnity.Core.Models.IR;

namespace GmToUnity.Core.Parsing;

/// <summary>
/// Loads a GameMaker Studio 2 (.yyp) project directory and deterministically produces a ProjectIr.
/// </summary>
public sealed class GmsProjectLoader
{
    public ProjectIr Load(string yypPath, ConversionOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(yypPath))
        {
            throw new ArgumentException("The .yyp file path cannot be empty.", nameof(yypPath));
        }

        var fullYypPath = Path.GetFullPath(yypPath);
        if (!File.Exists(fullYypPath))
        {
            throw new FileNotFoundException($"GMS2 project file not found: {fullYypPath}", fullYypPath);
        }

        var rootDir = Path.GetDirectoryName(fullYypPath)
            ?? throw new InvalidOperationException($"Could not determine parent directory for {fullYypPath}");

        var effectiveOptions = options ?? new ConversionOptions();
        if (effectiveOptions.PixelsPerUnit <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "PixelsPerUnit must be greater than zero.");
        }

        var yypJson = File.ReadAllText(fullYypPath);
        var gmsProject = JsonSerializer.Deserialize<GmsProject>(yypJson, GmsJsonOptions.Default)
            ?? throw new InvalidDataException($"Failed to deserialize .yyp file: {fullYypPath}");

        var projectIr = new ProjectIr
        {
            ProjectName = string.IsNullOrWhiteSpace(gmsProject.EffectiveName)
                ? Path.GetFileNameWithoutExtension(fullYypPath)
                : gmsProject.EffectiveName,
            SourceYypPath = fullYypPath,
            SourceRootDir = rootDir,
            GmsResourceVersion = gmsProject.ResourceVersion ?? string.Empty,
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            Options = effectiveOptions
        };

        var roomOrderLookup = BuildRoomOrderLookup(gmsProject);

        foreach (var entry in gmsProject.Resources)
        {
            var resRef = entry.Id;
            if (resRef is null || string.IsNullOrWhiteSpace(resRef.Path))
            {
                projectIr.Warnings.Add("Skipped a resource entry in .yyp with missing id/path.");
                continue;
            }

            var relativePath = NormalizeRelativePath(resRef.Path);
            var fullResourcePath = Path.GetFullPath(Path.Combine(rootDir, relativePath));
            if (!IsPathInsideRoot(fullResourcePath, rootDir))
            {
                projectIr.Warnings.Add($"Skipped resource outside project root: {resRef.Path}");
                continue;
            }

            var kind = ClassifyResourceKind(relativePath);
            if (!File.Exists(fullResourcePath))
            {
                projectIr.Warnings.Add($"Missing resource file '{relativePath}' for '{resRef.Name}'.");
                continue;
            }

            switch (kind)
            {
                case "Sprite":
                    LoadSprite(fullResourcePath, relativePath, resRef.Name, effectiveOptions.PixelsPerUnit, projectIr);
                    break;
                case "Object":
                    LoadObject(fullResourcePath, relativePath, resRef.Name, projectIr);
                    break;
                case "Room":
                    LoadRoom(fullResourcePath, relativePath, resRef.Name, roomOrderLookup, effectiveOptions.PixelsPerUnit, projectIr);
                    break;
                case "Script":
                    LoadScript(fullResourcePath, relativePath, resRef.Name, projectIr);
                    break;
                default:
                    projectIr.OtherResources.Add(new ResourceStubIr
                    {
                        Name = resRef.Name,
                        ResourceKind = kind,
                        RelativeYyPath = relativePath
                    });
                    break;
            }
        }

        projectIr.Rooms.Sort((a, b) =>
        {
            var cmp = a.OrderIndex.CompareTo(b.OrderIndex);
            return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        projectIr.Dependencies = DependencyGraphBuilder.Build(projectIr);
        return projectIr;
    }

    private static Dictionary<string, int> BuildRoomOrderLookup(GmsProject project)
    {
        var lookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < project.RoomOrderNodes.Count; i++)
        {
            var roomId = project.RoomOrderNodes[i].RoomId;
            if (roomId is null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(roomId.Path))
            {
                lookup[NormalizeRelativePath(roomId.Path)] = i;
            }

            if (!string.IsNullOrWhiteSpace(roomId.Name))
            {
                lookup[roomId.Name] = i;
            }
        }

        return lookup;
    }

    private static void LoadSprite(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        float ppu,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        var gmsSprite = JsonSerializer.Deserialize<GmsSprite>(json, GmsJsonOptions.Default);
        if (gmsSprite is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize sprite '{relativeYyPath}'.");
            return;
        }

        var spriteDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;
        var (originX, originY) = CoordinateConverter.ResolveSpriteOrigin(gmsSprite);
        var (pivotX, pivotY) = CoordinateConverter.GmsSpriteOriginToUnityPivot(originX, originY, gmsSprite.Width, gmsSprite.Height);

        var spriteIr = new SpriteIr
        {
            Name = GmsSchemaHelper.ResolveName(gmsSprite.Name, gmsSprite.PercentName, fallbackName),
            SourceYyPath = relativeYyPath,
            Width = gmsSprite.Width,
            Height = gmsSprite.Height,
            PixelsPerUnit = ppu,
            OriginX = originX,
            OriginY = originY,
            PivotX = pivotX,
            PivotY = pivotY,
            PlaybackSpeed = gmsSprite.Sequence?.PlaybackSpeed ?? 30f,
            PlaybackSpeedType = gmsSprite.Sequence?.PlaybackSpeedType ?? 0,
            BboxMode = gmsSprite.BboxMode,
            BboxLeft = gmsSprite.BboxLeft,
            BboxRight = gmsSprite.BboxRight,
            BboxTop = gmsSprite.BboxTop,
            BboxBottom = gmsSprite.BboxBottom,
            CollisionKind = gmsSprite.CollisionKind
        };

        foreach (var frame in gmsSprite.Frames)
        {
            var frameId = GmsSchemaHelper.ResolveName(frame.Name, frame.PercentName);
            if (string.IsNullOrWhiteSpace(frameId))
            {
                continue;
            }

            var pngFileName = $"{frameId}.png";
            var fullPngPath = Path.Combine(spriteDir, pngFileName);
            var relPngPath = string.IsNullOrEmpty(relativeDir) ? pngFileName : $"{relativeDir}/{pngFileName}";
            var exists = File.Exists(fullPngPath);
            if (!exists)
            {
                projectIr.Warnings.Add($"Sprite '{spriteIr.Name}' frame image not found: '{relPngPath}'.");
            }

            spriteIr.Frames.Add(new SpriteFrameIr
            {
                FrameId = frameId,
                RelativeImagePath = relPngPath,
                ExistsOnDisk = exists
            });
        }

        projectIr.Sprites.Add(spriteIr);
    }

    private static void LoadObject(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        var gmsObject = JsonSerializer.Deserialize<GmsObject>(json, GmsJsonOptions.Default);
        if (gmsObject is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize object '{relativeYyPath}'.");
            return;
        }

        var objectName = GmsSchemaHelper.ResolveName(gmsObject.Name, gmsObject.PercentName, fallbackName);
        var objectDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;

        var objectIr = new ObjectIr
        {
            Name = objectName,
            UnityClassName = CoordinateConverter.ToPascalCaseIdentifier(objectName),
            SourceYyPath = relativeYyPath,
            SpriteName = NullIfEmpty(gmsObject.SpriteId?.Name),
            SpriteMaskName = NullIfEmpty(gmsObject.SpriteMaskId?.Name),
            ParentObjectName = NullIfEmpty(gmsObject.ParentObjectId?.Name),
            Solid = gmsObject.Solid,
            Visible = gmsObject.Visible,
            Persistent = gmsObject.Persistent,
            Managed = gmsObject.Managed,
            Physics = new ObjectPhysicsIr
            {
                Enabled = gmsObject.PhysicsObject,
                Sensor = gmsObject.PhysicsSensor,
                Shape = gmsObject.PhysicsShape,
                Density = gmsObject.PhysicsDensity,
                Restitution = gmsObject.PhysicsRestitution,
                LinearDamping = gmsObject.PhysicsLinearDamping,
                AngularDamping = gmsObject.PhysicsAngularDamping,
                Friction = gmsObject.PhysicsFriction,
                StartAwake = gmsObject.PhysicsStartAwake,
                Kinematic = gmsObject.PhysicsKinematic
            }
        };

        foreach (var prop in gmsObject.Properties)
        {
            objectIr.Properties.Add(new ObjectPropertyIr
            {
                Name = prop.EffectiveName,
                VarType = prop.VarType,
                Value = prop.Value ?? string.Empty
            });
        }

        var loadedGmlFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ev in gmsObject.EventList)
        {
            var (fileName, displayName) = GmsEventFileResolver.Resolve(ev);
            var fullGmlPath = Path.Combine(objectDir, fileName);
            var relGmlPath = string.IsNullOrEmpty(relativeDir) ? fileName : $"{relativeDir}/{fileName}";
            var gmlCode = string.Empty;

            if (File.Exists(fullGmlPath))
            {
                gmlCode = File.ReadAllText(fullGmlPath);
                loadedGmlFiles.Add(fileName);
            }
            else
            {
                projectIr.Warnings.Add($"Missing event GML file '{relGmlPath}' for object '{objectName}'.");
            }

            objectIr.Events.Add(new ObjectEventIr
            {
                EventType = ev.EventType,
                EventNum = ev.EventNum,
                DisplayName = displayName,
                CollisionObjectName = NullIfEmpty(ev.CollisionObjectId?.Name),
                IsDnD = ev.IsDnD,
                GmlFileName = fileName,
                RelativeGmlPath = relGmlPath,
                GmlCode = gmlCode
            });
        }

        // Preserve any extra .gml files inside the object folder not explicitly listed in eventList
        if (Directory.Exists(objectDir))
        {
            foreach (var gmlFile in Directory.EnumerateFiles(objectDir, "*.gml", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var fileName = Path.GetFileName(gmlFile);
                if (loadedGmlFiles.Contains(fileName))
                {
                    continue;
                }

                var relGmlPath = string.IsNullOrEmpty(relativeDir) ? fileName : $"{relativeDir}/{fileName}";
                objectIr.Events.Add(new ObjectEventIr
                {
                    EventType = -1,
                    EventNum = -1,
                    DisplayName = Path.GetFileNameWithoutExtension(fileName),
                    GmlFileName = fileName,
                    RelativeGmlPath = relGmlPath,
                    GmlCode = File.ReadAllText(gmlFile)
                });
            }
        }

        projectIr.Objects.Add(objectIr);
    }

    private static void LoadRoom(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        Dictionary<string, int> roomOrderLookup,
        float ppu,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        var gmsRoom = JsonSerializer.Deserialize<GmsRoom>(json, GmsJsonOptions.Default);
        if (gmsRoom is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize room '{relativeYyPath}'.");
            return;
        }

        var roomName = GmsSchemaHelper.ResolveName(gmsRoom.Name, gmsRoom.PercentName, fallbackName);
        var roomDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;
        var width = gmsRoom.RoomSettings?.Width ?? 1366;
        var height = gmsRoom.RoomSettings?.Height ?? 768;

        var orderIndex = int.MaxValue;
        if (roomOrderLookup.TryGetValue(relativeYyPath, out var idxByPath))
        {
            orderIndex = idxByPath;
        }
        else if (roomOrderLookup.TryGetValue(roomName, out var idxByName))
        {
            orderIndex = idxByName;
        }

        var roomIr = new RoomIr
        {
            Name = roomName,
            SourceYyPath = relativeYyPath,
            OrderIndex = orderIndex,
            Width = width,
            Height = height,
            UnityWidth = width / ppu,
            UnityHeight = height / ppu,
            Persistent = gmsRoom.RoomSettings?.Persistent ?? false
        };

        // Load RoomCreationCode if specified or present in directory
        var creationCodeRel = NullIfEmpty(gmsRoom.CreationCodeFile);
        var creationCodeFull = creationCodeRel is not null
            ? Path.GetFullPath(Path.Combine(projectIr.SourceRootDir, NormalizeRelativePath(creationCodeRel)))
            : Path.Combine(roomDir, "RoomCreationCode.gml");

        if (File.Exists(creationCodeFull) && IsPathInsideRoot(creationCodeFull, projectIr.SourceRootDir))
        {
            roomIr.CreationCodePath = creationCodeRel ?? (string.IsNullOrEmpty(relativeDir) ? "RoomCreationCode.gml" : $"{relativeDir}/RoomCreationCode.gml");
            roomIr.CreationCodeGml = File.ReadAllText(creationCodeFull);
        }

        foreach (var layer in gmsRoom.Layers)
        {
            var layerIr = new RoomLayerIr
            {
                Name = layer.EffectiveName,
                LayerType = layer.EffectiveLayerType,
                Depth = layer.Depth,
                SortingOrder = CoordinateConverter.GmsDepthToSortingOrder(layer.Depth),
                Visible = layer.Visible,
                Color = layer.Colour.HasValue ? CoordinateConverter.GmsAbgrToRgba(layer.Colour.Value) : null,
                BackgroundSpriteName = NullIfEmpty(layer.SpriteId?.Name)
            };

            foreach (var inst in layer.Instances)
            {
                var instName = inst.EffectiveName;
                var objName = inst.ObjectId?.Name ?? string.Empty;
                var (unityX, unityY) = CoordinateConverter.GmsRoomToUnityPosition(inst.X, inst.Y, height, ppu);

                string? instCodePath = null;
                string? instCodeGml = null;
                if (inst.HasCreationCode && !string.IsNullOrWhiteSpace(instName))
                {
                    var ccFileName = $"InstanceCreationCode_{instName}.gml";
                    var ccFullPath = Path.Combine(roomDir, ccFileName);
                    var ccRelPath = string.IsNullOrEmpty(relativeDir) ? ccFileName : $"{relativeDir}/{ccFileName}";
                    if (File.Exists(ccFullPath))
                    {
                        instCodePath = ccRelPath;
                        instCodeGml = File.ReadAllText(ccFullPath);
                    }
                    else
                    {
                        projectIr.Warnings.Add($"Missing instance creation code '{ccRelPath}' in room '{roomName}'.");
                    }
                }

                layerIr.Instances.Add(new RoomInstanceIr
                {
                    InstanceName = instName,
                    ObjectName = objName,
                    GmsX = inst.X,
                    GmsY = inst.Y,
                    UnityX = unityX,
                    UnityY = unityY,
                    ScaleX = inst.ScaleX,
                    ScaleY = inst.ScaleY,
                    Rotation = inst.Rotation,
                    Color = CoordinateConverter.GmsAbgrToRgba(inst.Colour),
                    HasCreationCode = inst.HasCreationCode,
                    CreationCodePath = instCodePath,
                    CreationCodeGml = instCodeGml
                });
            }

            roomIr.Layers.Add(layerIr);
        }

        projectIr.Rooms.Add(roomIr);
    }

    private static void LoadScript(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        var gmsScript = JsonSerializer.Deserialize<GmsScript>(json, GmsJsonOptions.Default);
        if (gmsScript is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize script '{relativeYyPath}'.");
            return;
        }

        var scriptName = GmsSchemaHelper.ResolveName(gmsScript.Name, gmsScript.PercentName, fallbackName);
        var scriptDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;

        var expectedGmlName = $"{Path.GetFileNameWithoutExtension(fullYyPath)}.gml";
        var fullGmlPath = Path.Combine(scriptDir, expectedGmlName);
        if (!File.Exists(fullGmlPath))
        {
            fullGmlPath = Directory.EnumerateFiles(scriptDir, "*.gml", SearchOption.TopDirectoryOnly)
                .FirstOrDefault() ?? fullGmlPath;
        }

        var relGmlPath = string.IsNullOrEmpty(relativeDir)
            ? Path.GetFileName(fullGmlPath)
            : $"{relativeDir}/{Path.GetFileName(fullGmlPath)}";

        var gmlCode = string.Empty;
        if (File.Exists(fullGmlPath))
        {
            gmlCode = File.ReadAllText(fullGmlPath);
        }
        else
        {
            projectIr.Warnings.Add($"Missing script GML file '{relGmlPath}' for script '{scriptName}'.");
        }

        projectIr.Scripts.Add(new ScriptIr
        {
            Name = scriptName,
            UnityClassName = CoordinateConverter.ToPascalCaseIdentifier(scriptName),
            SourceYyPath = relativeYyPath,
            RelativeGmlPath = relGmlPath,
            IsCompatibility = gmsScript.IsCompatibility,
            IsDnD = gmsScript.IsDnD,
            GmlCode = gmlCode
        });
    }

    private static string ClassifyResourceKind(string relativePath)
    {
        var slashIndex = relativePath.IndexOf('/');
        var topFolder = slashIndex > 0
            ? relativePath[..slashIndex].ToLowerInvariant()
            : string.Empty;

        return topFolder switch
        {
            "sprites" => "Sprite",
            "objects" => "Object",
            "rooms" => "Room",
            "scripts" => "Script",
            "sounds" => "Sound",
            "tilesets" => "Tileset",
            "fonts" => "Font",
            "paths" => "Path",
            "shaders" => "Shader",
            "timelines" => "Timeline",
            "sequences" => "Sequence",
            "animcurves" => "AnimCurve",
            "notes" => "Note",
            "extensions" => "Extension",
            _ => "Other"
        };
    }

    private static string NormalizeRelativePath(string path) =>
        path.Replace('\\', '/').TrimStart('/');

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool IsPathInsideRoot(string fullPath, string rootDir)
    {
        var normalizedRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var normalizedFull = Path.GetFullPath(fullPath);
        return normalizedFull.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }
}
