using System.Text.Json;
using GmToUnity.Core.Models.Gms;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Security;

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
            if (!PathSafety.TryResolveInsideRoot(rootDir, relativePath, out var fullResourcePath))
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
                case "Sound":
                    LoadSound(fullResourcePath, relativePath, resRef.Name, projectIr);
                    break;
                case "Tileset":
                    LoadTileset(fullResourcePath, relativePath, resRef.Name, effectiveOptions.PixelsPerUnit, projectIr);
                    break;
                case "Font":
                    LoadFont(fullResourcePath, relativePath, resRef.Name, projectIr);
                    break;
                case "Path":
                    LoadPath(fullResourcePath, relativePath, resRef.Name, effectiveOptions.PixelsPerUnit, projectIr);
                    break;
                case "Shader":
                    LoadShader(fullResourcePath, relativePath, resRef.Name, projectIr);
                    break;
                case "AnimCurve":
                    LoadAnimCurve(fullResourcePath, relativePath, resRef.Name, projectIr);
                    break;
                case "Sequence":
                    LoadSequence(fullResourcePath, relativePath, resRef.Name, effectiveOptions.PixelsPerUnit, projectIr);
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
            if (!PathSafety.TryValidateSingleSegment(frameId, out _) ||
                !PathSafety.TryResolveSingleSegmentInsideRoot(spriteDir, pngFileName, out var fullPngPath) ||
                !PathSafety.IsExistingPathSafeInsideRoot(fullPngPath, projectIr.SourceRootDir))
            {
                projectIr.Warnings.Add($"Skipped unsafe sprite frame path '{frameId}' in sprite '{spriteIr.Name}'.");
                continue;
            }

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
            if (!PathSafety.TryResolveSingleSegmentInsideRoot(objectDir, fileName, out var fullGmlPath) ||
                !PathSafety.IsExistingPathSafeInsideRoot(fullGmlPath, projectIr.SourceRootDir))
            {
                projectIr.Warnings.Add($"Skipped unsafe event GML filename '{fileName}' for object '{objectName}'.");
                continue;
            }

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

                if (!PathSafety.IsExistingPathSafeInsideRoot(gmlFile, objectDir) ||
                    !PathSafety.IsExistingPathSafeInsideRoot(gmlFile, projectIr.SourceRootDir))
                {
                    projectIr.Warnings.Add($"Skipped unsafe extra GML file '{fileName}' for object '{objectName}'.");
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
        if (creationCodeRel is not null)
        {
            var normalizedCreationRel = NormalizeRelativePath(creationCodeRel);
            if (!PathSafety.TryResolveInsideRoot(projectIr.SourceRootDir, normalizedCreationRel, out var creationCodeFull))
            {
                projectIr.Warnings.Add($"Skipped unsafe room creation code path '{creationCodeRel}' in room '{roomName}'.");
            }
            else if (File.Exists(creationCodeFull))
            {
                roomIr.CreationCodePath = normalizedCreationRel;
                roomIr.CreationCodeGml = File.ReadAllText(creationCodeFull);
            }
        }
        else if (PathSafety.TryResolveSingleSegmentInsideRoot(roomDir, "RoomCreationCode.gml", out var defaultCreationFull) &&
                 PathSafety.IsExistingPathSafeInsideRoot(defaultCreationFull, projectIr.SourceRootDir) &&
                 File.Exists(defaultCreationFull))
        {
            roomIr.CreationCodePath = string.IsNullOrEmpty(relativeDir) ? "RoomCreationCode.gml" : $"{relativeDir}/RoomCreationCode.gml";
            roomIr.CreationCodeGml = File.ReadAllText(defaultCreationFull);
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
                if (!PathSafety.TryValidateSingleSegment(instName, out _) ||
                    !PathSafety.TryResolveSingleSegmentInsideRoot(roomDir, ccFileName, out var ccFullPath) ||
                    !PathSafety.IsExistingPathSafeInsideRoot(ccFullPath, projectIr.SourceRootDir))
                {
                    projectIr.Warnings.Add($"Skipped unsafe instance creation code path for instance '{instName}' in room '{roomName}'.");
                }
                else
                {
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
        string? fullGmlPath = null;
        if (PathSafety.TryResolveSingleSegmentInsideRoot(scriptDir, expectedGmlName, out var candidateGmlPath) &&
            PathSafety.IsExistingPathSafeInsideRoot(candidateGmlPath, projectIr.SourceRootDir) &&
            File.Exists(candidateGmlPath))
        {
            fullGmlPath = candidateGmlPath;
        }
        else if (Directory.Exists(scriptDir))
        {
            foreach (var fallbackGml in Directory.EnumerateFiles(scriptDir, "*.gml", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (PathSafety.IsExistingPathSafeInsideRoot(fallbackGml, scriptDir) &&
                    PathSafety.IsExistingPathSafeInsideRoot(fallbackGml, projectIr.SourceRootDir))
                {
                    fullGmlPath = fallbackGml;
                    break;
                }

                projectIr.Warnings.Add($"Skipped unsafe script GML file '{Path.GetFileName(fallbackGml)}' for script '{scriptName}'.");
            }
        }

        var resolvedGmlFileName = fullGmlPath is not null ? Path.GetFileName(fullGmlPath) : expectedGmlName;
        var relGmlPath = string.IsNullOrEmpty(relativeDir)
            ? resolvedGmlFileName
            : $"{relativeDir}/{resolvedGmlFileName}";

        var gmlCode = string.Empty;
        if (fullGmlPath is not null && File.Exists(fullGmlPath))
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

    private static readonly string[] SupportedAudioExtensions = [".wav", ".ogg", ".mp3", ".aiff", ".flac"];
    private static readonly string[] SupportedFontExtensions = [".ttf", ".otf"];

    private static void LoadSound(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsSound? gmsSound;
        try
        {
            gmsSound = JsonSerializer.Deserialize<GmsSound>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in sound '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsSound is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize sound '{relativeYyPath}'.");
            return;
        }

        var soundName = GmsSchemaHelper.ResolveName(gmsSound.Name, gmsSound.PercentName, fallbackName);
        var soundDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;

        string? resolvedFileName = null;
        string? resolvedRelativePath = null;
        var existsOnDisk = false;

        var explicitSoundFile = NullIfEmpty(gmsSound.SoundFile);
        if (explicitSoundFile is not null)
        {
            if (!PathSafety.TryValidateSingleSegment(explicitSoundFile, out _) ||
                !PathSafety.TryResolveSingleSegmentInsideRoot(soundDir, explicitSoundFile, out var fullAudioPath) ||
                !PathSafety.IsExistingPathSafeInsideRoot(fullAudioPath, projectIr.SourceRootDir))
            {
                projectIr.Warnings.Add($"Skipped unsafe audio file path '{explicitSoundFile}' in sound '{soundName}'.");
            }
            else
            {
                resolvedFileName = explicitSoundFile;
                resolvedRelativePath = string.IsNullOrEmpty(relativeDir) ? explicitSoundFile : $"{relativeDir}/{explicitSoundFile}";
                existsOnDisk = File.Exists(fullAudioPath);
                if (!existsOnDisk)
                {
                    projectIr.Warnings.Add($"Sound '{soundName}' audio file not found: '{resolvedRelativePath}'.");
                }
            }
        }
        else if (Directory.Exists(soundDir))
        {
            foreach (var candidate in Directory.EnumerateFiles(soundDir, "*", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var ext = Path.GetExtension(candidate);
                if (!SupportedAudioExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!PathSafety.IsExistingPathSafeInsideRoot(candidate, soundDir) ||
                    !PathSafety.IsExistingPathSafeInsideRoot(candidate, projectIr.SourceRootDir))
                {
                    projectIr.Warnings.Add($"Skipped unsafe audio file '{Path.GetFileName(candidate)}' in sound '{soundName}'.");
                    continue;
                }

                resolvedFileName = Path.GetFileName(candidate);
                resolvedRelativePath = string.IsNullOrEmpty(relativeDir) ? resolvedFileName : $"{relativeDir}/{resolvedFileName}";
                existsOnDisk = true;
                break;
            }
        }

        projectIr.Sounds.Add(new SoundIr
        {
            Name = soundName,
            SourceYyPath = relativeYyPath,
            SoundFileName = resolvedFileName,
            RelativeAudioPath = resolvedRelativePath,
            ExistsOnDisk = existsOnDisk,
            Volume = Math.Clamp(gmsSound.Volume, 0f, 1f),
            Preload = gmsSound.Preload,
            AudioType = gmsSound.AudioType,
            SampleRate = gmsSound.SampleRate > 0 ? gmsSound.SampleRate : 44100,
            BitRate = gmsSound.BitRate,
            BitDepth = gmsSound.BitDepth,
            Compression = gmsSound.Compression,
            Duration = Math.Max(0f, gmsSound.Duration),
            AudioGroupName = NullIfEmpty(gmsSound.AudioGroupId?.Name)
        });
    }

    private static void LoadTileset(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        float ppu,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsTileset? gmsTileset;
        try
        {
            gmsTileset = JsonSerializer.Deserialize<GmsTileset>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in tileset '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsTileset is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize tileset '{relativeYyPath}'.");
            return;
        }

        var tilesetName = GmsSchemaHelper.ResolveName(gmsTileset.Name, gmsTileset.PercentName, fallbackName);
        var tileWidth = gmsTileset.TileWidth > 0 ? gmsTileset.TileWidth : 16;
        var tileHeight = gmsTileset.TileHeight > 0 ? gmsTileset.TileHeight : 16;

        projectIr.Tilesets.Add(new TilesetIr
        {
            Name = tilesetName,
            SourceYyPath = relativeYyPath,
            SpriteName = NullIfEmpty(gmsTileset.SpriteId?.Name),
            TileWidth = tileWidth,
            TileHeight = tileHeight,
            UnityTileWidth = tileWidth / ppu,
            UnityTileHeight = tileHeight / ppu,
            TileOffsetX = Math.Max(0, gmsTileset.TileOffsetX),
            TileOffsetY = Math.Max(0, gmsTileset.TileOffsetY),
            TileHSep = Math.Max(0, gmsTileset.TileHSep),
            TileVSep = Math.Max(0, gmsTileset.TileVSep),
            TileCount = Math.Max(0, gmsTileset.TileCount),
            OutColumns = Math.Max(0, gmsTileset.OutColumns)
        });
    }

    private static void LoadFont(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsFont? gmsFont;
        try
        {
            gmsFont = JsonSerializer.Deserialize<GmsFont>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in font '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsFont is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize font '{relativeYyPath}'.");
            return;
        }

        var fontName = GmsSchemaHelper.ResolveName(gmsFont.Name, gmsFont.PercentName, fallbackName);
        var fontDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;

        string? relTtfPath = null;
        var existsOnDisk = false;
        if (Directory.Exists(fontDir))
        {
            foreach (var candidate in Directory.EnumerateFiles(fontDir, "*", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var ext = Path.GetExtension(candidate);
                if (!SupportedFontExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!PathSafety.IsExistingPathSafeInsideRoot(candidate, fontDir) ||
                    !PathSafety.IsExistingPathSafeInsideRoot(candidate, projectIr.SourceRootDir))
                {
                    projectIr.Warnings.Add($"Skipped unsafe font file '{Path.GetFileName(candidate)}' in font '{fontName}'.");
                    continue;
                }

                var fileName = Path.GetFileName(candidate);
                relTtfPath = string.IsNullOrEmpty(relativeDir) ? fileName : $"{relativeDir}/{fileName}";
                existsOnDisk = true;
                break;
            }
        }

        projectIr.Fonts.Add(new FontIr
        {
            Name = fontName,
            SourceYyPath = relativeYyPath,
            FontFamily = gmsFont.FontName ?? string.Empty,
            Size = gmsFont.Size > 0f ? gmsFont.Size : 12f,
            Bold = gmsFont.Bold,
            Italic = gmsFont.Italic,
            AntiAlias = gmsFont.AntiAlias,
            UsesSdf = gmsFont.UsesSdf,
            IncludeTtf = gmsFont.IncludeTtf,
            RelativeTtfPath = relTtfPath,
            ExistsOnDisk = existsOnDisk
        });
    }

    private static void LoadPath(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        float ppu,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsPath? gmsPath;
        try
        {
            gmsPath = JsonSerializer.Deserialize<GmsPath>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in path '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsPath is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize path '{relativeYyPath}'.");
            return;
        }

        var pathName = GmsSchemaHelper.ResolveName(gmsPath.Name, gmsPath.PercentName, fallbackName);
        var pathIr = new PathIr
        {
            Name = pathName,
            SourceYyPath = relativeYyPath,
            Kind = gmsPath.Kind,
            Closed = gmsPath.Closed,
            Precision = gmsPath.Precision
        };

        foreach (var pt in gmsPath.Points ?? [])
        {
            if (pt is null)
            {
                continue;
            }

            pathIr.Points.Add(new PathPointIr
            {
                GmsX = pt.X,
                GmsY = pt.Y,
                UnityX = pt.X / ppu,
                UnityY = -pt.Y / ppu,
                Speed = pt.Speed
            });
        }

        projectIr.Paths.Add(pathIr);
    }

    private static void LoadShader(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsShader? gmsShader;
        try
        {
            gmsShader = JsonSerializer.Deserialize<GmsShader>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in shader '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsShader is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize shader '{relativeYyPath}'.");
            return;
        }

        var shaderName = GmsSchemaHelper.ResolveName(gmsShader.Name, gmsShader.PercentName, fallbackName);
        var shaderDir = Path.GetDirectoryName(fullYyPath)!;
        var relativeDir = Path.GetDirectoryName(relativeYyPath)?.Replace('\\', '/') ?? string.Empty;
        var baseName = Path.GetFileNameWithoutExtension(fullYyPath);

        var (relVsh, vshSource) = TryReadShaderFile(shaderDir, relativeDir, $"{baseName}.vsh", projectIr.SourceRootDir, shaderName, projectIr);
        var (relFsh, fshSource) = TryReadShaderFile(shaderDir, relativeDir, $"{baseName}.fsh", projectIr.SourceRootDir, shaderName, projectIr);

        projectIr.Shaders.Add(new ShaderIr
        {
            Name = shaderName,
            SourceYyPath = relativeYyPath,
            ShaderType = gmsShader.ShaderType,
            RelativeVertexPath = relVsh,
            RelativeFragmentPath = relFsh,
            VertexSource = vshSource,
            FragmentSource = fshSource,
            UnityShaderName = $"GmToUnity/{shaderName}"
        });
    }

    private static void LoadAnimCurve(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsAnimCurve? gmsCurve;
        try
        {
            gmsCurve = JsonSerializer.Deserialize<GmsAnimCurve>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in animcurve '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsCurve is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize animcurve '{relativeYyPath}'.");
            return;
        }

        var curveName = GmsSchemaHelper.ResolveName(gmsCurve.Name, gmsCurve.PercentName, fallbackName);
        var curveIr = new AnimCurveIr
        {
            Name = curveName,
            SourceYyPath = relativeYyPath,
            FunctionType = gmsCurve.Function
        };

        foreach (var ch in gmsCurve.Channels ?? [])
        {
            if (ch is null)
            {
                continue;
            }

            var channelName = GmsSchemaHelper.ResolveName(ch.Name, ch.PercentName, $"channel_{curveIr.Channels.Count}");
            var channelIr = new AnimCurveChannelIr
            {
                Name = channelName,
                Visible = ch.Visible,
                Color = CoordinateConverter.GmsAbgrToRgba(unchecked((uint)ch.Colour))
            };

            foreach (var pt in (ch.Points ?? []).Where(p => p is not null).OrderBy(p => p!.X))
            {
                channelIr.Points.Add(new AnimCurvePointIr
                {
                    X = pt!.X,
                    Y = pt.Y,
                    Th0 = pt.Th0,
                    Th1 = pt.Th1,
                    Tv0 = pt.Tv0,
                    Tv1 = pt.Tv1
                });
            }

            curveIr.Channels.Add(channelIr);
        }

        projectIr.AnimCurves.Add(curveIr);
    }

    private static void LoadSequence(
        string fullYyPath,
        string relativeYyPath,
        string fallbackName,
        float ppu,
        ProjectIr projectIr)
    {
        var json = File.ReadAllText(fullYyPath);
        GmsSequence? gmsSeq;
        try
        {
            gmsSeq = JsonSerializer.Deserialize<GmsSequence>(json, GmsJsonOptions.Default);
        }
        catch (JsonException ex)
        {
            projectIr.Warnings.Add($"Malformed JSON in sequence '{relativeYyPath}': {ex.Message}");
            return;
        }

        if (gmsSeq is null)
        {
            projectIr.Warnings.Add($"Failed to deserialize sequence '{relativeYyPath}'.");
            return;
        }

        var seqName = GmsSchemaHelper.ResolveName(gmsSeq.Name, gmsSeq.PercentName, fallbackName);
        var fps = gmsSeq.PlaybackSpeed > 0f ? gmsSeq.PlaybackSpeed : 30f;
        var seqIr = new SequenceIr
        {
            Name = seqName,
            SourceYyPath = relativeYyPath,
            LengthFrames = gmsSeq.Length > 0f ? gmsSeq.Length : 60f,
            PlaybackMode = gmsSeq.Playback,
            PlaybackSpeed = fps,
            PlaybackSpeedType = gmsSeq.PlaybackSpeedType,
            XOrigin = gmsSeq.XOrigin,
            YOrigin = gmsSeq.YOrigin
        };

        CollectSequenceTracks(gmsSeq.Tracks, string.Empty, gmsSeq.XOrigin, gmsSeq.YOrigin, fps, ppu, seqIr.Tracks);
        projectIr.Sequences.Add(seqIr);
    }

    private static void CollectSequenceTracks(
        List<GmsSequenceTrack>? tracks,
        string parentPath,
        float xOrigin,
        float yOrigin,
        float fps,
        float ppu,
        List<SequenceTrackIr> output)
    {
        if (tracks is null || tracks.Count == 0)
        {
            return;
        }

        foreach (var track in tracks)
        {
            if (track is null)
            {
                continue;
            }

            var trackName = GmsSchemaHelper.ResolveName(track.Name, track.PercentName, "Track");
            var trackType = track.ResourceType ?? string.Empty;
            var currentPath = string.IsNullOrEmpty(parentPath) ? trackName : $"{parentPath}/{trackName}";

            if (trackType.Equals("GMGroupTrack", StringComparison.OrdinalIgnoreCase))
            {
                CollectSequenceTracks(track.Tracks, currentPath, xOrigin, yOrigin, fps, ppu, output);
                continue;
            }

            if (IsSequenceParameterTrack(trackName, trackType))
            {
                continue;
            }

            var trackIr = new SequenceTrackIr
            {
                Name = trackName,
                TrackPath = currentPath,
                TrackType = trackType,
                TargetAssetName = TryExtractTrackTargetAssetName(track.Keyframes)
            };

            foreach (var child in track.Tracks ?? [])
            {
                if (child is null)
                {
                    continue;
                }

                var childName = GmsSchemaHelper.ResolveName(child.Name, child.PercentName, string.Empty);
                var childType = child.ResourceType ?? string.Empty;

                if (childName.Equals("position", StringComparison.OrdinalIgnoreCase))
                {
                    ParseVec2TrackKeyframes(child.Keyframes, fps, isPosition: true, xOrigin, yOrigin, ppu, trackIr.PositionKeyframes);
                }
                else if (childName.Equals("scale", StringComparison.OrdinalIgnoreCase))
                {
                    ParseVec2TrackKeyframes(child.Keyframes, fps, isPosition: false, 0f, 0f, 1f, trackIr.ScaleKeyframes);
                }
                else if (childName.Equals("rotation", StringComparison.OrdinalIgnoreCase))
                {
                    ParseScalarTrackKeyframes(child.Keyframes, fps, isColorAlpha: false, trackIr.RotationKeyframes);
                }
                else if (childName.Equals("alpha", StringComparison.OrdinalIgnoreCase) ||
                         childName.Equals("image_alpha", StringComparison.OrdinalIgnoreCase))
                {
                    ParseScalarTrackKeyframes(child.Keyframes, fps, isColorAlpha: false, trackIr.AlphaKeyframes);
                }
                else if (childName.Equals("colourMultiply", StringComparison.OrdinalIgnoreCase) ||
                         childName.Equals("colorMultiply", StringComparison.OrdinalIgnoreCase) ||
                         childType.Equals("GMColourTrack", StringComparison.OrdinalIgnoreCase))
                {
                    ParseScalarTrackKeyframes(child.Keyframes, fps, isColorAlpha: true, trackIr.AlphaKeyframes);
                }
                else if (!IsSequenceParameterTrack(childName, childType) && child.Tracks is { Count: > 0 })
                {
                    CollectSequenceTracks([child], currentPath, xOrigin, yOrigin, fps, ppu, output);
                }
            }

            trackIr.PositionKeyframes.Sort((a, b) => a.Frame.CompareTo(b.Frame));
            trackIr.ScaleKeyframes.Sort((a, b) => a.Frame.CompareTo(b.Frame));
            trackIr.RotationKeyframes.Sort((a, b) => a.Frame.CompareTo(b.Frame));
            trackIr.AlphaKeyframes.Sort((a, b) => a.Frame.CompareTo(b.Frame));

            output.Add(trackIr);
        }
    }

    private static bool IsSequenceParameterTrack(string name, string resourceType) =>
        resourceType.Equals("GMRealTrack", StringComparison.OrdinalIgnoreCase) ||
        resourceType.Equals("GMColourTrack", StringComparison.OrdinalIgnoreCase) ||
        resourceType.Equals("GMBoolTrack", StringComparison.OrdinalIgnoreCase) ||
        resourceType.Equals("GMStringTrack", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("position", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("scale", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("rotation", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("origin", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("alpha", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("image_alpha", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("colourMultiply", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("colorMultiply", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<JsonElement> EnumerateKeyframes(JsonElement? keyframesElement)
    {
        if (keyframesElement is not JsonElement root || root.ValueKind == JsonValueKind.Null)
        {
            yield break;
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                yield return item;
            }
            yield break;
        }

        if (root.ValueKind == JsonValueKind.Object &&
            TryGetPropertyCaseInsensitive(root, "Keyframes", out var listProp) &&
            listProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in listProp.EnumerateArray())
            {
                yield return item;
            }
        }
    }

    private static string? TryExtractTrackTargetAssetName(JsonElement? keyframesElement)
    {
        foreach (var kf in EnumerateKeyframes(keyframesElement))
        {
            if (!TryGetPropertyCaseInsensitive(kf, "Channels", out var channels) || channels.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (TryGetPropertyCaseInsensitive(channels, "0", out var ch0) && ch0.ValueKind == JsonValueKind.Object)
            {
                if (TryGetPropertyCaseInsensitive(ch0, "Id", out var idObj) && idObj.ValueKind == JsonValueKind.Object &&
                    TryGetPropertyCaseInsensitive(idObj, "name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
                {
                    return NullIfEmpty(nameProp.GetString());
                }

                if (TryGetPropertyCaseInsensitive(ch0, "SpriteId", out var spriteObj) && spriteObj.ValueKind == JsonValueKind.Object &&
                    TryGetPropertyCaseInsensitive(spriteObj, "name", out var spriteName) && spriteName.ValueKind == JsonValueKind.String)
                {
                    return NullIfEmpty(spriteName.GetString());
                }

                if (TryGetPropertyCaseInsensitive(ch0, "ObjectId", out var objId) && objId.ValueKind == JsonValueKind.Object &&
                    TryGetPropertyCaseInsensitive(objId, "name", out var objName) && objName.ValueKind == JsonValueKind.String)
                {
                    return NullIfEmpty(objName.GetString());
                }
            }
        }

        return null;
    }

    private static void ParseVec2TrackKeyframes(
        JsonElement? keyframesElement,
        float fps,
        bool isPosition,
        float xOrigin,
        float yOrigin,
        float ppu,
        List<SequenceVec2KeyframeIr> output)
    {
        foreach (var kf in EnumerateKeyframes(keyframesElement))
        {
            var frame = TryReadFloatProperty(kf, "Key", 0f);
            if (!TryGetPropertyCaseInsensitive(kf, "Channels", out var channels) || channels.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var hasX = TryReadChannelFloat(channels, "0", out var rawX);
            var hasY = TryReadChannelFloat(channels, "1", out var rawY);
            if (!hasX && !hasY)
            {
                continue;
            }

            var gmsX = hasX ? rawX : (isPosition ? 0f : 1f);
            var gmsY = hasY ? rawY : (isPosition ? 0f : 1f);
            var unityX = isPosition ? (gmsX - xOrigin) / ppu : gmsX;
            var unityY = isPosition ? -(gmsY - yOrigin) / ppu : gmsY;

            output.Add(new SequenceVec2KeyframeIr
            {
                Frame = frame,
                TimeSeconds = frame / fps,
                GmsX = gmsX,
                GmsY = gmsY,
                UnityX = unityX,
                UnityY = unityY
            });
        }
    }

    private static void ParseScalarTrackKeyframes(
        JsonElement? keyframesElement,
        float fps,
        bool isColorAlpha,
        List<SequenceScalarKeyframeIr> output)
    {
        foreach (var kf in EnumerateKeyframes(keyframesElement))
        {
            var frame = TryReadFloatProperty(kf, "Key", 0f);
            if (!TryGetPropertyCaseInsensitive(kf, "Channels", out var channels) || channels.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            float value;
            if (isColorAlpha)
            {
                if (TryReadChannelFloat(channels, "3", out var ch3Alpha))
                {
                    value = Math.Clamp(ch3Alpha, 0f, 1f);
                }
                else if (TryGetPropertyCaseInsensitive(channels, "0", out var ch0) && ch0.ValueKind == JsonValueKind.Object &&
                         TryGetPropertyCaseInsensitive(ch0, "Colour", out var colourProp) && colourProp.ValueKind == JsonValueKind.Number &&
                         colourProp.TryGetInt64(out var rawColour))
                {
                    var rgba = CoordinateConverter.GmsAbgrToRgba(unchecked((uint)rawColour));
                    value = rgba.A;
                }
                else if (TryReadChannelFloat(channels, "0", out var ch0Real))
                {
                    value = Math.Clamp(ch0Real, 0f, 1f);
                }
                else
                {
                    continue;
                }
            }
            else
            {
                if (!TryReadChannelFloat(channels, "0", out value))
                {
                    continue;
                }
            }

            output.Add(new SequenceScalarKeyframeIr
            {
                Frame = frame,
                TimeSeconds = frame / fps,
                Value = value
            });
        }
    }

    private static bool TryReadChannelFloat(JsonElement channels, string channelKey, out float value)
    {
        value = 0f;
        if (!TryGetPropertyCaseInsensitive(channels, channelKey, out var chObj) || chObj.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (TryGetPropertyCaseInsensitive(chObj, "RealValue", out var realProp) && realProp.ValueKind == JsonValueKind.Number)
        {
            return realProp.TryGetSingle(out value);
        }

        if (TryGetPropertyCaseInsensitive(chObj, "Value", out var valProp) && valProp.ValueKind == JsonValueKind.Number)
        {
            return valProp.TryGetSingle(out value);
        }

        return false;
    }

    private static float TryReadFloatProperty(JsonElement obj, string propertyName, float fallback)
    {
        if (TryGetPropertyCaseInsensitive(obj, propertyName, out var prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetSingle(out var val))
        {
            return val;
        }

        return fallback;
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement obj, string propertyName, out JsonElement value)
    {
        if (obj.TryGetProperty(propertyName, out value))
        {
            return true;
        }

        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static (string? RelativePath, string Source) TryReadShaderFile(
        string shaderDir,
        string relativeDir,
        string fileName,
        string sourceRootDir,
        string shaderName,
        ProjectIr projectIr)
    {
        if (!PathSafety.TryResolveSingleSegmentInsideRoot(shaderDir, fileName, out var fullPath) ||
            !PathSafety.IsExistingPathSafeInsideRoot(fullPath, sourceRootDir))
        {
            projectIr.Warnings.Add($"Skipped unsafe shader file '{fileName}' in shader '{shaderName}'.");
            return (null, string.Empty);
        }

        if (!File.Exists(fullPath))
        {
            return (null, string.Empty);
        }

        var relPath = string.IsNullOrEmpty(relativeDir) ? fileName : $"{relativeDir}/{fileName}";
        return (relPath, File.ReadAllText(fullPath));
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

}
