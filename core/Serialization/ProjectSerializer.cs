using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Serialization;

/// <summary>The file could not be read as a Hausplaner project. The message is German and meant for the UI.</summary>
public sealed class ProjectFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Reads and writes <c>.hausplan</c> files: UTF-8 JSON, indented, versioned by <c>formatVersion</c>.
/// Older versions are migrated step by step (vN → vN+1) before they are read.
/// </summary>
public static class ProjectSerializer
{
    public const string FileExtension = ".hausplan";

    /// <summary>Migrations from version N (key) to N+1, operating on the raw JSON.</summary>
    private static readonly Dictionary<int, Action<JsonObject>> Migrations = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep umlauts readable in Git diffs
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(Project project) => JsonSerializer.Serialize(ToDto(project), Options);

    public static Project Deserialize(string json)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new ProjectFormatException("Die Datei enthält kein Hausplaner-Projekt.");
        }
        catch (JsonException e)
        {
            throw new ProjectFormatException("Die Datei ist kein gültiges JSON.", e);
        }

        var version = root["formatVersion"]?.GetValue<int>()
            ?? throw new ProjectFormatException("Die Datei enthält keine Formatversion.");
        if (version > Project.CurrentFormatVersion)
            throw new ProjectFormatException(
                $"Die Datei stammt aus einer neueren Hausplaner-Version (Format {version}, unterstützt bis {Project.CurrentFormatVersion}).");
        if (version < 1) throw new ProjectFormatException($"Unbekannte Formatversion {version}.");

        for (; version < Project.CurrentFormatVersion; version++)
        {
            Migrations[version](root);
            root["formatVersion"] = version + 1;
        }

        ProjectDto dto;
        try
        {
            dto = root.Deserialize<ProjectDto>(Options) ?? throw new ProjectFormatException("Die Datei ist leer.");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            throw new ProjectFormatException("Die Datei hat ein ungültiges Format.", e);
        }
        return FromDto(dto);
    }

    /// <summary>Writes atomically (temp file + move), so a crash never leaves a half-written project.</summary>
    public static void SaveToFile(Project project, string path)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, Serialize(project), new System.Text.UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    public static Project LoadFromFile(string path) => Deserialize(File.ReadAllText(path));

    private static ProjectDto ToDto(Project project) => new()
    {
        FormatVersion = Project.CurrentFormatVersion,
        Name = project.Name,
        Settings = new SettingsDto
        {
            MaxRiser = project.Settings.MaxRiser, Tread = project.Settings.Tread, GridSize = project.Settings.GridSize, NorthAngle = project.Settings.NorthAngle,
        },
        Levels = project.Levels.Select(ToDto).ToList(),
    };

    private static LevelDto ToDto(Level level)
    {
        // Orphaned room infos (anchor in no room) are dropped when saving.
        var rooms = RoomDetection.Detect(level);
        return new LevelDto
        {
            Id = level.Id,
            Name = level.Name,
            Elevation = level.Elevation,
            WallHeight = level.WallHeight,
            SlabThickness = level.SlabThickness,
            Nodes = level.Nodes.Select(n => new NodeDto { Id = n.Id, X = n.X, Y = n.Y }).ToList(),
            Walls = level.Walls.Select(w => new WallDto
            {
                Id = w.Id, A = w.A, B = w.B, Thickness = w.Thickness, Height = w.Height, LoadBearing = w.LoadBearing, ToRoof = w.ToRoof, Align = w.Align == WallAlign.Center ? null : w.Align, Locked = w.Locked ? true : null, Material = w.Material, Bias = w.Bias == 0 ? null : w.Bias,
            }).ToList(),
            Stairs = level.Stairs.Select(s => new StairDto
            {
                Id = s.Id, Path = s.Path.Select(p => new PointDto { X = p.X, Y = p.Y }).ToList(), Width = s.Width,
                Floating = s.Floating ? true : null,
            }).ToList(),
            Roofs = level.Roofs.Select(r => new RoofDto
            {
                Id = r.Id, Min = new PointDto { X = r.Min.X, Y = r.Min.Y }, Max = new PointDto { X = r.Max.X, Y = r.Max.Y },
                Kind = r.Kind, Pitch = r.Pitch, RidgeAlongY = r.RidgeAlongY, Overhang = r.Overhang, Flip = r.Flip, KneeWall = r.KneeWall,
            }).ToList(),
            Furniture = level.Furniture.Select(f => new FurnitureDto
            {
                Id = f.Id, Type = f.Type, X = f.Position.X, Y = f.Position.Y, Rotation = f.Rotation,
                Width = f.Width, Depth = f.Depth, Height = f.Height,
            }).ToList(),
            Pipes = level.Pipes.Count == 0 ? null : level.Pipes.Select(p => new PipeDto
            {
                Id = p.Id, Kind = p.Kind, Path = p.Path.Select(q => new PointDto { X = q.X, Y = q.Y }).ToList(),
            }).ToList(),
            Openings = level.Openings.Select(o => new OpeningDto
            {
                Id = o.Id, WallId = o.WallId, Kind = o.Kind, Offset = o.Offset, Width = o.Width, Height = o.Height,
                SillHeight = o.SillHeight, Flip = o.Flip, HingeAtB = o.HingeAtB,
                Style = o.Style == DoorStyle.Single ? null : o.Style, Glazed = o.Glazed ? true : null,
            }).ToList(),
            FloorZones = level.FloorZones.Select(z => new FloorZoneDto
            {
                Id = z.Id, Polygon = z.Polygon.Select(p => new PointDto { X = p.X, Y = p.Y }).ToList(),
                HeightOffset = z.HeightOffset, Material = z.Material, EdgeStyle = z.EdgeStyle,
            }).ToList(),
            RoomInfos = level.RoomInfos
                .Where(i => rooms.Any(r => ReferenceEquals(r.Info, i)))
                .Select(i => new RoomInfoDto
                {
                    Id = i.Id, AnchorX = i.AnchorX, AnchorY = i.AnchorY, Name = i.Name,
                    FloorMaterial = i.FloorMaterial, CeilingHeight = i.CeilingHeight,
                }).ToList(),
        };
    }

    private static Project FromDto(ProjectDto dto)
    {
        var project = new Project { Name = dto.Name };
        if (dto.Settings is { } s) project.Settings = new ProjectSettings(s.MaxRiser, s.Tread, s.GridSize, ((s.NorthAngle % 360) + 360) % 360);
        if (dto.Levels.Count == 0) throw new ProjectFormatException("Das Projekt enthält kein Geschoss.");
        foreach (var l in dto.Levels)
        {
            RequireId(l.Id, "Geschoss");
            if (project.Levels.Any(x => x.Id == l.Id)) throw new ProjectFormatException($"Geschoss-ID '{l.Id}' ist doppelt.");
            var level = new Level(l.Id)
            {
                Name = l.Name, Elevation = l.Elevation, WallHeight = l.WallHeight, SlabThickness = l.SlabThickness,
            };
            var ids = new HashSet<string>();
            foreach (var n in l.Nodes)
            {
                Unique(ids, n.Id, "Knoten");
                level.NodeList.Add(new WallNode(n.Id, n.X, n.Y));
            }
            foreach (var w in l.Walls)
            {
                Unique(ids, w.Id, "Wand");
                if (level.FindNode(w.A) is null || level.FindNode(w.B) is null)
                    throw new ProjectFormatException($"Wand '{w.Id}' verweist auf einen unbekannten Knoten.");
                if (w.Thickness <= 0) throw new ProjectFormatException($"Wand '{w.Id}' hat keine gültige Dicke.");
                if (w.Align is { } align && !Enum.IsDefined(align)) throw new ProjectFormatException($"Wand '{w.Id}' hat eine ungültige Ausrichtung.");
                level.WallList.Add(new Wall(w.Id, w.A, w.B, w.Thickness, w.Height, w.LoadBearing, w.ToRoof, w.Align ?? WallAlign.Center, w.Locked ?? false, w.Material is { Length: > 0 } m ? m : null, w.Bias ?? 0));
            }
            foreach (var o in l.Openings)
            {
                Unique(ids, o.Id, "Öffnung");
                if (level.FindWall(o.WallId) is null)
                    throw new ProjectFormatException($"Öffnung '{o.Id}' verweist auf eine unbekannte Wand.");
                if (o.Width <= 0 || o.Height <= 0 || o.SillHeight < 0)
                    throw new ProjectFormatException($"Öffnung '{o.Id}' hat ungültige Maße.");
                level.OpeningList.Add(new Opening(o.Id, o.WallId, o.Kind, o.Offset, o.Width, o.Height, o.SillHeight, o.Flip, o.HingeAtB,
                    o.Style ?? DoorStyle.Single, o.Glazed ?? false));
            }
            foreach (var z in l.FloorZones)
            {
                Unique(ids, z.Id, "Bodenzone");
                level.FloorZoneList.Add(new FloorZone(z.Id, z.Polygon.Select(p => new Point2(p.X, p.Y)).ToArray(),
                    z.HeightOffset, z.Material, z.EdgeStyle));
            }
            foreach (var st in l.Stairs ?? [])
            {
                Unique(ids, st.Id, "Treppe");
                var path = st.Path.Select(p => new Point2(p.X, p.Y)).ToArray();
                if (StairLayout.Validate(path, st.Width) is { } reason)
                    throw new ProjectFormatException($"Treppe '{st.Id}' ist ungültig: {reason}");
                level.StairList.Add(new Stair(st.Id, path, st.Width, st.Floating ?? false));
            }
            foreach (var r in l.Roofs ?? [])
            {
                Unique(ids, r.Id, "Dach");
                if (!Enum.IsDefined(r.Kind)) throw new ProjectFormatException($"Dach '{r.Id}' hat eine unbekannte Form.");
                var roof = new Roof(r.Id, new Point2(r.Min.X, r.Min.Y), new Point2(r.Max.X, r.Max.Y), r.Kind, r.Pitch,
                    r.RidgeAlongY, r.Overhang, r.Flip, r.KneeWall);
                if (RoofLayout.Validate(roof) is { } reason) throw new ProjectFormatException($"Dach '{r.Id}' ist ungültig: {reason}");
                level.RoofList.Add(roof);
            }
            foreach (var f in l.Furniture ?? [])
            {
                Unique(ids, f.Id, "Möbel");
                var furniture = new Furniture(f.Id, f.Type, new Point2(f.X, f.Y), f.Rotation, f.Width, f.Depth, f.Height);
                if (FurnitureLayout.Validate(furniture) is { } reason) throw new ProjectFormatException($"Möbel '{f.Id}' ist ungültig: {reason}");
                level.FurnitureList.Add(furniture);
            }
            foreach (var p in l.Pipes ?? [])
            {
                Unique(ids, p.Id, "Leitung");
                var path = (p.Path ?? []).Select(q => new Point2(q.X, q.Y)).ToArray();
                if (Pipe.Validate(p.Kind, path) is { } reason) throw new ProjectFormatException($"Leitung '{p.Id}' ist ungültig: {reason}");
                level.PipeList.Add(new Pipe(p.Id, p.Kind, path));
            }
            foreach (var r in l.RoomInfos)
            {
                Unique(ids, r.Id, "Raum");
                level.RoomInfoList.Add(new RoomInfo(r.Id, r.AnchorX, r.AnchorY, r.Name, r.FloorMaterial, r.CeilingHeight));
            }
            // Repairs hand-edited files; a file written by Hausplaner is already normalized.
            WallGraph.Normalize(level);
            project.AddLevel(level);
        }
        return project;
    }

    private static void RequireId(string? id, string what)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ProjectFormatException($"{what} ohne ID gefunden.");
    }

    private static void Unique(HashSet<string> ids, string? id, string what)
    {
        RequireId(id, what);
        if (!ids.Add(id!)) throw new ProjectFormatException($"ID '{id}' ist doppelt vergeben ({what}).");
    }
}
