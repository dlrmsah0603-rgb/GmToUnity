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

        foreach (var entry in gmsProject.Resources ?? [])
        {
            if (entry is null)
            {
                projectIr.Warnings.Add("Skipped a null resource entry in .yyp.");
                continue;
            }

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
        var nodes = project.RoomOrderNodes ?? [];
        for (var i = 0; i < nodes.Count; i++)
        {
            var roomId = nodes[i]?.RoomId;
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
        GmsSprite? gmsSprite;
        try
        {
            gmsSprite = JsonSerializer.Deserialize<GmsSprite>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in sprite '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsSprite is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize sprite '{relativeYyPath}'.");
            return;
        }

        var spriteName = GmsSchemaHelper.ResolveName(gmsSprite.Name, gmsSprite.PercentName, fallbackName);
        var spriteDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;
        var (originX, originY) = CoordinateConverter.ResolveSpriteOrigin(gmsSprite);
        var (pivotX, pivotY) = CoordinateConverter.GmsSpriteOriginToUnityPivot(originX, originY, gmsSprite.Width, gmsSprite.Height);

        var bboxLeft = gmsSprite.BboxLeft ?? 0;
        var bboxTop = gmsSprite.BboxTop ?? 0;
        var bboxRight = gmsSprite.BboxRight ?? Math.Max(0, gmsSprite.Width - 1);
        var bboxBottom = gmsSprite.BboxBottom ?? Math.Max(0, gmsSprite.Height - 1);

        if (bboxRight < bboxLeft)
        {
            projectIr.Warnings.Add($"Sprite '{spriteName}' has inverted horizontal bbox ({bboxLeft}..{bboxRight}); clamping right edge.");
            bboxRight = bboxLeft;
        }

        if (bboxBottom < bboxTop)
        {
            projectIr.Warnings.Add($"Sprite '{spriteName}' has inverted vertical bbox ({bboxTop}..{bboxBottom}); clamping bottom edge.");
            bboxBottom = bboxTop;
        }

        var (colliderOffsetX, colliderOffsetY, colliderSizeX, colliderSizeY) =
            CoordinateConverter.GmsSpriteBboxToUnityCollider(bboxLeft, bboxRight, bboxTop, bboxBottom, originX, originY, ppu);

        var spriteIr = new SpriteIr
        {
            Name = spriteName,
            SourceYyPath = relativeYyPath,
            Width = gmsSprite.Width,
            Height = gmsSprite.Height,
            UnityWidth = gmsSprite.Width / ppu,
            UnityHeight = gmsSprite.Height / ppu,
            PixelsPerUnit = ppu,
            OriginX = originX,
            OriginY = originY,
            PivotX = pivotX,
            PivotY = pivotY,
            PlaybackSpeed = gmsSprite.Sequence?.PlaybackSpeed ?? 30f,
            PlaybackSpeedType = gmsSprite.Sequence?.PlaybackSpeedType ?? 0,
            BboxMode = gmsSprite.BboxMode,
            BboxLeft = bboxLeft,
            BboxRight = bboxRight,
            BboxTop = bboxTop,
            BboxBottom = bboxBottom,
            ColliderOffsetX = colliderOffsetX,
            ColliderOffsetY = colliderOffsetY,
            ColliderSizeX = colliderSizeX,
            ColliderSizeY = colliderSizeY,
            CollisionKind = gmsSprite.CollisionKind
        };

        foreach (var frame in gmsSprite.Frames ?? [])
        {
            if (frame is null)
            {
                continue;
            }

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
        GmsObject? gmsObject;
        try
        {
            gmsObject = JsonSerializer.Deserialize<GmsObject>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in object '{relativeYyPath}': {ex.Message}");
            return;
        }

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

        foreach (var prop in gmsObject.Properties ?? [])
        {
            if (prop is null)
            {
                continue;
            }

            objectIr.Properties.Add(new ObjectPropertyIr
            {
                Name = prop.EffectiveName,
                VarType = prop.VarType,
                Value = prop.Value ?? string.Empty
            });
        }

        var loadedGmlFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ev in gmsObject.EventList ?? [])
        {
            if (ev is null)
            {
                continue;
            }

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
        GmsRoom? gmsRoom;
        try
        {
            gmsRoom = JsonSerializer.Deserialize<GmsRoom>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in room '{relativeYyPath}': {ex.Message}");
            return;
        }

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
        if (width <= 0)
        {
            projectIr.Warnings.Add($"Room '{roomName}' had non-positive width ({width}); defaulting to 1366.");
            width = 1366;
        }

        if (height <= 0)
        {
            projectIr.Warnings.Add($"Room '{roomName}' had non-positive height ({height}); defaulting to 768.");
            height = 768;
        }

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
            Persistent = gmsRoom.RoomSettings?.Persistent ?? false,
            UnityBootstrapperClassName = $"{CoordinateConverter.ToPascalCaseIdentifier(roomName)}RoomBootstrap"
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

        foreach (var layer in gmsRoom.Layers ?? [])
        {
            ParseRoomLayer(layer, height, ppu, roomName, roomDir, relativeDir, projectIr, roomIr.Layers);
        }

        projectIr.Rooms.Add(roomIr);
    }

    private static void ParseRoomLayer(
        GmsRoomLayer? layer,
        int roomHeight,
        float ppu,
        string roomName,
        string roomDir,
        string relativeDir,
        ProjectIr projectIr,
        List<RoomLayerIr> targetLayers)
    {
        if (layer is null)
        {
            projectIr.Warnings.Add($"Skipped null layer entry in room '{roomName}'.");
            return;
        }

        var layerType = layer.EffectiveLayerType;
        var layerColor = layer.Colour.HasValue ? CoordinateConverter.GmsAbgrToRgba(layer.Colour.Value) : null;
        var bgSpriteName = NullIfEmpty(layer.SpriteId?.Name);

        var layerIr = new RoomLayerIr
        {
            Name = layer.EffectiveName,
            LayerType = layerType,
            Depth = layer.Depth,
            SortingOrder = CoordinateConverter.GmsDepthToSortingOrder(layer.Depth),
            Visible = layer.Visible,
            Color = layerColor,
            BackgroundSpriteName = bgSpriteName
        };

        if (layerType.Equals("GMRBackgroundLayer", StringComparison.OrdinalIgnoreCase))
        {
            layerIr.Background = new RoomBackgroundLayerIr
            {
                SpriteName = bgSpriteName,
                Color = layerColor,
                HTiled = layer.HTiled,
                VTiled = layer.VTiled,
                Stretch = layer.Stretch,
                HSpeed = layer.HSpeed,
                VSpeed = layer.VSpeed,
                OffsetX = layer.X,
                OffsetY = layer.Y,
                AnimationFps = layer.AnimationFps,
                AnimationSpeedType = layer.AnimationSpeedType
            };
        }
        else if (layerType.Equals("GMRTileLayer", StringComparison.OrdinalIgnoreCase))
        {
            var (unityOffsetX, unityOffsetY) = CoordinateConverter.GmsRoomToUnityPosition(layer.X, layer.Y, roomHeight, ppu);
            layerIr.TileMap = new RoomTileLayerIr
            {
                TilesetName = NullIfEmpty(layer.TilesetId?.Name),
                OffsetX = layer.X,
                OffsetY = layer.Y,
                UnityOffsetX = unityOffsetX,
                UnityOffsetY = unityOffsetY,
                GridWidth = Math.Max(0, layer.Tiles?.SerialiseWidth ?? 0),
                GridHeight = Math.Max(0, layer.Tiles?.SerialiseHeight ?? 0),
                TileDataFormat = layer.Tiles?.TileDataFormat ?? 0,
                TileData = layer.Tiles?.TileSerialiseData?.ToList() ?? [],
                TileCompressedData = layer.Tiles?.TileCompressedData?.ToList() ?? []
            };
        }

        foreach (var asset in layer.Assets ?? [])
        {
            if (asset is null)
            {
                continue;
            }

            var (assetUnityX, assetUnityY) = CoordinateConverter.GmsRoomToUnityPosition(asset.X, asset.Y, roomHeight, ppu);
            layerIr.Assets.Add(new RoomAssetIr
            {
                Name = asset.EffectiveName,
                AssetType = asset.EffectiveAssetType,
                SpriteName = NullIfEmpty(asset.SpriteId?.Name),
                GmsX = asset.X,
                GmsY = asset.Y,
                UnityX = assetUnityX,
                UnityY = assetUnityY,
                ScaleX = asset.ScaleX,
                ScaleY = asset.ScaleY,
                Rotation = asset.Rotation,
                Color = CoordinateConverter.GmsAbgrToRgba(asset.Colour ?? 0xFFFFFFFFu),
                HeadPosition = asset.HeadPosition,
                AnimationSpeed = asset.AnimationSpeed
            });
        }

        foreach (var inst in layer.Instances ?? [])
        {
            if (inst is null)
            {
                continue;
            }

            var instName = inst.EffectiveName;
            var objName = inst.ObjectId?.Name ?? string.Empty;
            var (unityX, unityY) = CoordinateConverter.GmsRoomToUnityPosition(inst.X, inst.Y, roomHeight, ppu);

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
                Color = CoordinateConverter.GmsAbgrToRgba(inst.Colour ?? 0xFFFFFFFFu),
                HasCreationCode = inst.HasCreationCode,
                CreationCodePath = instCodePath,
                CreationCodeGml = instCodeGml
            });
        }

        targetLayers.Add(layerIr);

        foreach (var subLayer in layer.SubLayers ?? [])
        {
            ParseRoomLayer(subLayer, roomHeight, ppu, roomName, roomDir, relativeDir, projectIr, targetLayers);
        }
    }

    private static void LoadScript(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsScript? gmsScript;
        try
        {
            gmsScript = JsonSerializer.Deserialize<GmsScript>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in script '{relativeYyPath}': {ex.Message}");
            return;
        }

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
