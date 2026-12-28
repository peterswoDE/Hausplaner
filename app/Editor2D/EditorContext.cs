using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>Shared editor state: project, command stack, active level, selection, file state and tool defaults.</summary>
public sealed class EditorContext
{
    private WallFootprint? _outlines;
    private IReadOnlyList<Room>? _rooms;
    private IReadOnlyList<RoomFloor>? _floors;
    private IReadOnlyList<PointD[]>? _floorHoles;
    private IReadOnlyList<StairGeometry>? _stairs;
    private IReadOnlyList<RoofGeometry>? _roofs;
    private IReadOnlyList<DimensionChain>? _dimensions;
    private WallFootprint? _belowOutlines;
    private ICommand? _heightCommand;

    public EditorContext(Project project)
    {
        Project = project;
        LevelId = project.GroundLevel.Id;
        Stack.Changed += change =>
        {
            InvalidateCaches();
            _belowOutlines = null;
            if (change.LevelId is { } changed && changed != LevelId && Project.Levels.Any(l => l.Id == changed))
            {
                LevelId = changed; // undo/redo on another level: show that level
                LevelChanged?.Invoke();
            }
            if (!Project.Levels.Any(l => l.Id == LevelId)) // the active level was deleted (or its creation undone)
            {
                LevelId = Project.Levels[0].Id;
                LevelChanged?.Invoke();
            }
            IsDirty = true;
            ValidateSelection();
            ModelChanged?.Invoke();
        };
    }

    public Project Project { get; private set; }
    public CommandStack Stack { get; } = new();
    public string LevelId { get; private set; }
    public Level Level => Project.GetLevel(LevelId);

    /// <summary>Path of the open file, or null for a new, never saved project.</summary>
    public string? FilePath { get; private set; }

    /// <summary>Changed since the last save/load.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Multiple selection (two or more elements); empty while a single element or nothing is selected.</summary>
    public ElementSet Group { get; private set; } = ElementSet.Empty;

    /// <summary>Copied elements (Strg+C), detached from the level they came from.</summary>
    public ElementClip? Clipboard { get; private set; }

    public string? SelectedNodeId { get; private set; }
    public string? SelectedWallId { get; private set; }

    /// <summary>A point inside the selected room; rooms are derived, so the selection follows this point.</summary>
    public PointD? SelectedRoomPoint { get; private set; }

    public string? SelectedZoneId { get; private set; }

    public string? SelectedOpeningId { get; private set; }

    public string? SelectedStairId { get; private set; }

    public Stair? SelectedStair => SelectedStairId is { } id ? Level.FindStair(id) : null;

    public string? SelectedRoofId { get; private set; }

    public string? SelectedFurnitureId { get; private set; }

    public Furniture? SelectedFurniture => SelectedFurnitureId is { } id ? Level.FindFurniture(id) : null;

    public string? SelectedPipeId { get; private set; }

    public Pipe? SelectedPipe => SelectedPipeId is { } id ? Level.FindPipe(id) : null;

    /// <summary>Kind of pipe the pipe tool draws.</summary>
    public PipeKind NewPipeKind { get; set; } = PipeKind.Wastewater;

    public RoofGeometry? SelectedRoof => SelectedRoofId is { } id ? Roofs.FirstOrDefault(r => r.Roof.Id == id) : null;

    /// <summary>Form and pitch for new roofs: the last ones created or edited.</summary>
    public RoofKind NewRoofKind { get; set; } = RoofKind.Gable;

    public int NewRoofPitch { get; set; } = Roof.DefaultPitch;

    /// <summary>Cached geometry of the active level's roofs.</summary>
    public IReadOnlyList<RoofGeometry> Roofs => _roofs ??= RoofLayout.ComputeAll(Level);

    public Opening? SelectedOpening => SelectedOpeningId is { } id ? Level.FindOpening(id) : null;

    public FloorZone? SelectedZone => SelectedZoneId is { } id ? Level.FloorZones.FirstOrDefault(z => z.Id == id) : null;

    public Room? SelectedRoom => SelectedRoomPoint is { } p ? RoomDetection.RoomAt(Rooms, p) : null;

    /// <summary>Thickness for new walls (mm).</summary>
    public int WallThickness { get; set; } = Wall.DefaultExteriorThickness;

    /// <summary>New walls are load-bearing (default for the 24 cm exterior preset).</summary>
    public bool NewWallLoadBearing { get; set; } = true;

    /// <summary>Side of the drawn line new walls lie on (wall tool, seen in drawing direction).</summary>
    public WallAlign NewWallAlign { get; set; } = WallAlign.Center;

    /// <summary>Where the walls of a new room lie relative to the drawn rectangle (room tool).</summary>
    public RectangleAlign NewRectangleAlign { get; set; } = RectangleAlign.Center;

    /// <summary>Kind of opening the door tool inserts: door, passage or gate (garage door).</summary>
    public OpeningKind NewDoorKind { get; set; } = OpeningKind.Door;

    /// <summary>Style and glazing of new doors.</summary>
    public DoorStyle NewDoorStyle { get; set; } = DoorStyle.Single;

    public bool NewDoorGlazed { get; set; }

    public int NewDoorWidth { get; set; } = Opening.DefaultDoorWidth;
    public int NewDoorHeight { get; set; } = Opening.DefaultDoorHeight;
    public int NewGateWidth { get; set; } = Opening.DefaultGateWidth;
    public int NewGateHeight { get; set; } = Opening.DefaultGateHeight;
    public int NewWindowWidth { get; set; } = Opening.DefaultWindowWidth;
    public int NewWindowHeight { get; set; } = Opening.DefaultWindowHeight;
    public int NewWindowSill { get; set; } = Opening.DefaultWindowSill;

    /// <summary>Edge style for new floor zones.</summary>
    public EdgeStyle NewZoneEdge { get; set; } = EdgeStyle.Steps;

    /// <summary>Width for new stairs (mm).</summary>
    public int StairWidth { get; set; } = Stair.DefaultWidth;

    /// <summary>New stairs are floating (treads only).</summary>
    public bool NewStairFloating { get; set; }

    /// <summary>The level below the active one (shown pale in the floor plan), or null.</summary>
    public Level? LevelBelow => Project.LevelBelow(Level);

    /// <summary>Cached wall footprints of the level below (drawn pale), or null if there is none.</summary>
    public WallFootprint? LevelBelowOutlines => LevelBelow is { } below ? _belowOutlines ??= WallOutlines.Compute(below) : null;

    /// <summary>Cached openings in the active level's floor (stairs coming up from below).</summary>
    public IReadOnlyList<PointD[]> FloorHoles => _floorHoles ??= StairLayout.FloorHoles(Project, Level);

    /// <summary>Cached geometry of the active level's stairs.</summary>
    public IReadOnlyList<StairGeometry> Stairs =>
        _stairs ??= Level.Stairs.Select(s => StairLayout.Compute(s, Level, Project.Settings)).ToList();

    /// <summary>Height offset for new floor zones (mm).</summary>
    public int NewZoneHeight { get; set; } = 170;

    /// <summary>Cached wall footprints, recomputed after each model change.</summary>
    public WallFootprint Outlines => _outlines ??= WallOutlines.Compute(Level);

    /// <summary>Cached rooms, recomputed after each model change.</summary>
    public IReadOnlyList<Room> Rooms => _rooms ??= RoomDetection.Detect(Level, Outlines);

    /// <summary>Show exterior dimension chains and room sizes in the floor plan (level bar „Maße“).</summary>
    public bool ShowDimensions { get; set; } = true;

    /// <summary>Cached exterior dimension chains of the active level.</summary>
    public IReadOnlyList<DimensionChain> Dimensions => _dimensions ??= PlanDimensions.Compute(Level, Outlines, Rooms);

    /// <summary>Cached floor layouts (heights, steps, warnings) per room.</summary>
    public IReadOnlyList<RoomFloor> Floors => _floors ??= FloorLayout.ComputeAll(Rooms, Level, Project.Settings, FloorHoles);

    public event Action? ModelChanged;

    /// <summary>Raised after the active level changed.</summary>
    public event Action? LevelChanged;
    public event Action? SelectionChanged;
    public event Action? FileStateChanged;

    /// <summary>Raised after a new or loaded project replaced the previous one.</summary>
    public event Action? ProjectReplaced;

    public void Execute(ICommand command) => Stack.Execute(command);

    /// <summary>Replaces the project (new or loaded); history and selection are cleared.</summary>
    public void LoadProject(Project project, string? filePath)
    {
        Project = project;
        LevelId = project.GroundLevel.Id;
        InvalidateCaches();
        FilePath = filePath;
        Select(null, null);
        Stack.Clear(); // raises ModelChanged
        MarkSaved(filePath);
        LevelChanged?.Invoke();
        ProjectReplaced?.Invoke();
    }

    /// <summary>Makes another level the active one (level bar, Bild↑/Bild↓).</summary>
    public void SetLevel(string levelId)
    {
        if (levelId == LevelId || !Project.Levels.Any(l => l.Id == levelId)) return;
        LevelId = levelId;
        InvalidateCaches();
        Select(null, null);
        LevelChanged?.Invoke();
    }

    private void InvalidateCaches()
    {
        _outlines = null;
        _rooms = null;
        _floors = null;
        _floorHoles = null;
        _stairs = null;
        _roofs = null;
        _dimensions = null;
        _belowOutlines = null;
    }

    public void MarkSaved(string? filePath)
    {
        FilePath = filePath;
        IsDirty = false;
        FileStateChanged?.Invoke();
    }

    public void Select(string? nodeId, string? wallId, PointD? roomPoint = null, string? zoneId = null, string? openingId = null,
        string? stairId = null, string? roofId = null, string? furnitureId = null, string? pipeId = null)
    {
        if (SelectedNodeId == nodeId && SelectedWallId == wallId && SelectedRoomPoint == roomPoint && SelectedZoneId == zoneId
            && SelectedOpeningId == openingId && SelectedStairId == stairId && SelectedRoofId == roofId
            && SelectedFurnitureId == furnitureId && SelectedPipeId == pipeId && Group.IsEmpty) return;
        Group = ElementSet.Empty;
        SelectedRoofId = roofId;
        SelectedFurnitureId = furnitureId;
        SelectedPipeId = pipeId;
        SelectedOpeningId = openingId;
        SelectedStairId = stairId;
        SelectedNodeId = nodeId;
        SelectedWallId = wallId;
        SelectedRoomPoint = roomPoint;
        SelectedZoneId = zoneId;
        _heightCommand = null;
        SelectionChanged?.Invoke();
    }

    public void ClearSelection() => Select(null, null);

    /// <summary>
    /// Selects a group. Missing ids are dropped; a single remaining element becomes a normal selection, so the panel
    /// shows its properties.
    /// </summary>
    public void SelectGroup(ElementSet set)
    {
        set = set.ExistingIn(Level);
        if (set.Count <= 1)
        {
            Select(null, set.Walls.FirstOrDefault(), zoneId: set.Zones.FirstOrDefault(), openingId: set.Openings.FirstOrDefault(),
                stairId: set.Stairs.FirstOrDefault(), roofId: set.Roofs.FirstOrDefault(), furnitureId: set.Furniture.FirstOrDefault(),
                pipeId: set.Pipes.FirstOrDefault());
            return;
        }
        Select(null, null);
        Group = set;
        _heightCommand = null;
        SelectionChanged?.Invoke();
    }

    /// <summary>The selection as a group (a single element counts too); empty for a node, a room or nothing.</summary>
    public ElementSet SelectionAsSet()
    {
        if (!Group.IsEmpty) return Group;
        var id = SelectedWallId ?? SelectedOpeningId ?? SelectedZoneId ?? SelectedStairId ?? SelectedRoofId ?? SelectedFurnitureId ?? SelectedPipeId;
        return id is null ? ElementSet.Empty : ElementSet.Of(Level, id);
    }

    /// <summary>Strg+C: copies the selection; false if nothing copyable is selected.</summary>
    public bool CopySelection()
    {
        var set = SelectionAsSet();
        if (set.IsEmpty) return false;
        var clip = ElementClip.From(Level, set);
        if (clip.Count == 0) return false; // e.g. only an opening without its wall
        Clipboard = clip;
        return true;
    }

    /// <summary>
    /// Strg+V: inserts the clipboard into the active level, centred at <paramref name="at"/> (on the 10-cm grid); without a
    /// position at the original place, on the original level 1 m to the right and down. The pasted elements are selected.
    /// </summary>
    public bool Paste(PointD? at)
    {
        if (Clipboard is not { } clip) return false;
        Point2 offset;
        if (at is { } p)
        {
            var centre = clip.Centre;
            offset = new Point2((int)(Math.Round((p.X - centre.X) / 100) * 100), (int)(Math.Round((p.Y - centre.Y) / 100) * 100));
        }
        else offset = clip.SourceLevelId == LevelId ? new Point2(1000, -1000) : default;
        var command = new PasteElementsCommand(Project, LevelId, clip, offset);
        if (!Stack.Execute(command)) return false;
        SelectGroup(command.Pasted);
        return true;
    }

    /// <summary>Strg+D: a copy of the selection 1 m to the right and down, without touching the clipboard.</summary>
    public bool DuplicateSelection()
    {
        var set = SelectionAsSet();
        if (set.IsEmpty) return false;
        var command = new PasteElementsCommand(Project, LevelId, ElementClip.From(Level, set), new Point2(1000, -1000), "Duplizieren");
        if (!Stack.Execute(command)) return false;
        SelectGroup(command.Pasted);
        return true;
    }

    /// <summary>„In Geschoss kopieren“: copies the selection to the same place on another level and switches there.</summary>
    public bool CopySelectionToLevel(string levelId)
    {
        var set = SelectionAsSet();
        if (set.IsEmpty || levelId == LevelId) return false;
        var clip = ElementClip.From(Level, set);
        var command = new PasteElementsCommand(Project, levelId, clip, default, "In Geschoss kopieren");
        if (!Stack.Execute(command)) return false; // Stack.Changed switches to the target level
        SetLevel(levelId);
        SelectGroup(command.Pasted);
        return true;
    }

    /// <summary>Strg+A: everything on the active level.</summary>
    public void SelectAll()
    {
        var level = Level;
        SelectGroup(new ElementSet(
            level.Walls.Select(w => w.Id).ToHashSet(), level.Openings.Select(o => o.Id).ToHashSet(),
            level.FloorZones.Select(z => z.Id).ToHashSet(), level.Stairs.Select(s => s.Id).ToHashSet(),
            level.Roofs.Select(r => r.Id).ToHashSet(), level.Furniture.Select(f => f.Id).ToHashSet(),
            level.Pipes.Select(p => p.Id).ToHashSet()));
    }

    public void DeleteSelection()
    {
        if (!Group.IsEmpty)
        {
            var g = Group;
            Execute(new DeleteElementsCommand(Project, LevelId, [.. g.Walls], [], [.. g.Zones], [.. g.Openings], [.. g.Stairs],
                [.. g.Roofs], [.. g.Furniture], [.. g.Pipes]));
            return;
        }
        if (SelectedWallId is null && SelectedNodeId is null && SelectedZoneId is null && SelectedOpeningId is null
            && SelectedStairId is null && SelectedRoofId is null && SelectedFurnitureId is null && SelectedPipeId is null) return;
        Execute(new DeleteElementsCommand(Project, LevelId,
            SelectedWallId is null ? [] : [SelectedWallId],
            SelectedNodeId is null ? [] : [SelectedNodeId],
            SelectedZoneId is null ? [] : [SelectedZoneId],
            SelectedOpeningId is null ? [] : [SelectedOpeningId],
            SelectedStairId is null ? [] : [SelectedStairId],
            SelectedRoofId is null ? [] : [SelectedRoofId],
            SelectedFurnitureId is null ? [] : [SelectedFurnitureId],
            SelectedPipeId is null ? [] : [SelectedPipeId]));
    }

    /// <summary>
    /// Changes the height of the selected zone by <paramref name="deltaMm"/> (mouse wheel, ±). Consecutive changes
    /// of the same zone merge into one undo step.
    /// </summary>
    public void ChangeSelectedZoneHeight(int deltaMm)
    {
        if (SelectedZone is not { } zone) return;
        var height = Math.Clamp(zone.HeightOffset + deltaMm, -MaxZoneHeight, MaxZoneHeight);
        SetSelectedZoneHeight(height, merge: true);
    }

    public void SetSelectedZoneHeight(int heightMm, bool merge = false)
    {
        if (SelectedZone is not { } zone || zone.HeightOffset == heightMm) return;
        var command = new SetFloorZoneCommand(Project, LevelId, zone.Id, heightOffset: heightMm);
        var previous = merge ? _heightCommand : null;
        _heightCommand = Stack.Amend(previous, command) ? command : null;
        NewZoneHeight = heightMm;
    }

    public const int MaxZoneHeight = 3000;

    /// <summary>
    /// Turns the selected furniture by <paramref name="degrees"/> (counter-clockwise). With <paramref name="merge"/>,
    /// consecutive turns (mouse wheel) form one undo step.
    /// </summary>
    public void RotateSelectedFurniture(int degrees, bool merge = false)
    {
        if (SelectedFurniture is not { } f) return;
        var command = new SetFurnitureCommand(Project, LevelId, f with { Rotation = f.Rotation + degrees }, "Möbel drehen");
        var previous = merge ? _heightCommand : null;
        _heightCommand = Stack.Amend(previous, command) ? command : null;
    }

    private void ValidateSelection()
    {
        var node = SelectedNodeId is not null && Level.FindNode(SelectedNodeId) is not null ? SelectedNodeId : null;
        var wall = SelectedWallId is not null && Level.FindWall(SelectedWallId) is not null ? SelectedWallId : null;
        var room = SelectedRoom is not null ? SelectedRoomPoint : null;
        var zone = SelectedZone is not null ? SelectedZoneId : null;
        var opening = SelectedOpening is not null ? SelectedOpeningId : null;
        var stair = SelectedStair is not null ? SelectedStairId : null;
        var roof = SelectedRoofId is not null && Level.FindRoof(SelectedRoofId) is not null ? SelectedRoofId : null;
        var furniture = SelectedFurniture is not null ? SelectedFurnitureId : null;
        var pipe = SelectedPipe is not null ? SelectedPipeId : null;
        var heightCommand = _heightCommand;
        if (!Group.IsEmpty)
        {
            var group = Group.ExistingIn(Level);
            if (group.Count != Group.Count) SelectGroup(group);
            return;
        }
        Select(node, wall, room, zone, opening, stair, roof, furniture, pipe);
        _heightCommand = heightCommand; // a height change must not end the wheel merge
    }
}
