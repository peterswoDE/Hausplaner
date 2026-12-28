using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.App.Persistence;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Ui;

/// <summary>Right panel: properties of the selection (wall, node, room), or defaults for new walls.</summary>
public partial class PropertiesPanel : PanelContainer
{
    private EditorContext _context = null!;
    private Label _title = null!;
    private Label _info = null!;
    private VBoxContainer _thicknessBox = null!;
    private Label _thicknessLabel = null!;
    private SpinBox _thickness = null!;
    private VBoxContainer _roomBox = null!;
    private LineEdit _roomName = null!;
    private PointD? _editedRoomPoint;
    private VBoxContainer _zoneBox = null!;
    private OptionButton _roomFloor = null!;
    private OptionButton _zoneMaterial = null!;
    private Label _wallMaterialLabel = null!;
    private OptionButton _wallMaterial = null!;
    private SpinBox _zoneHeight = null!;
    private OptionButton _zoneEdge = null!;
    private VBoxContainer _openingBox = null!;
    private OptionButton _openingKind = null!;
    private SpinBox _openingWidth = null!;
    private SpinBox _openingHeight = null!;
    private Label _openingSillLabel = null!;
    private SpinBox _openingSill = null!;
    private HBoxContainer _doorButtons = null!;
    private Button _doorHinge = null!;
    private VBoxContainer _doorStyleBox = null!;
    private OptionButton _doorStyle = null!;
    private CheckBox _doorGlazed = null!;
    private CheckBox _loadBearing = null!;
    private CheckBox _toRoof = null!;
    private CheckBox _locked = null!;
    private Label _wallAngleLabel = null!;
    private SpinBox _wallAngle = null!;
    private VBoxContainer _roofBox = null!;
    private OptionButton _roofKind = null!;
    private Label _roofPitchLabel = null!;
    private SpinBox _roofPitch = null!;
    private SpinBox _roofOverhang = null!;
    private SpinBox _roofKneeWall = null!;
    private Button _roofTurn = null!;
    private Button _roofFlip = null!;
    private VBoxContainer _stairBox = null!;
    private SpinBox _stairWidth = null!;
    private CheckBox _stairFloating = null!;
    private VBoxContainer _stairEdit = null!;
    private Button _stairLanding = null!;
    private readonly HBoxContainer[] _landingRows = new HBoxContainer[2];
    private readonly Label[] _landingLabels = new Label[2];
    private readonly SpinBox[] _landingSteps = new SpinBox[2];
    private VBoxContainer _levelBox = null!;
    private VBoxContainer _groupBox = null!;
    private OptionButton _groupTargetLevel = null!;
    private SpinBox _northAngle = null!;
    private LineEdit _levelName = null!;
    private SpinBox _levelWallHeight = null!;
    private SpinBox _levelSlab = null!;
    private Button _levelDelete = null!;
    private VBoxContainer _furnitureBox = null!;
    private VBoxContainer _pipeBox = null!;
    private OptionButton _pipeKind = null!;
    private SpinBox _furnitureWidth = null!;
    private SpinBox _furnitureDepth = null!;
    private SpinBox _furnitureHeight = null!;
    private SpinBox _furnitureRotation = null!;
    private VBoxContainer _libraryBox = null!;
    private Tree _library = null!;
    private FurnitureLibrary _models = null!;
    private FurnitureTool _furnitureTool = null!;
    private ToolKind _activeTool;
    private VBoxContainer _roofExtras = null!;
    private bool _updating;
    private AppSettings _settings = null!;
    private readonly Button[] _presetButtons = new Button[3];
    private readonly SpinBox[] _presetSpins = new SpinBox[3];
    private VBoxContainer _presetEdit = null!;
    private Label _wallAlignLabel = null!;
    private OptionButton _wallAlign = null!;
    private VBoxContainer _thickenBox = null!;
    private SpinBox _thickenBy = null!;
    private Label _openingFormatLabel = null!;
    private OptionButton _openingFormat = null!;
    private Label _zoneEdgeLabel = null!;

    /// <summary>Standard sizes (Rohbaumaß) offered for doors and garage doors, width × height in mm.</summary>
    private static readonly (int Width, int Height)[] DoorFormats = [(635, 2010), (760, 2010), (885, 2010), (1010, 2010), (1135, 2010), (885, 2135), (1010, 2135)];
    private static readonly (int Width, int Height)[] DoubleDoorFormats = [(1260, 2010), (1385, 2010), (1510, 2010), (1760, 2010), (2010, 2010), (1510, 2135), (1760, 2135)];
    private static readonly (int Width, int Height)[] GateFormats = [(2375, 2000), (2500, 2125), (2750, 2125), (3000, 2125), (5000, 2125)];

    public void Init(EditorContext context, FurnitureLibrary models, FurnitureTool furnitureTool, AppSettings settings)
    {
        _context = context;
        _models = models;
        _settings = settings;
        _furnitureTool = furnitureTool;
        models.Changed += FillLibrary;
        context.SelectionChanged += Refresh;
        context.ModelChanged += Refresh;
        context.LevelChanged += Refresh;
    }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(250, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        AddChild(box);

        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 18);
        box.AddChild(_title);

        _roomBox = new VBoxContainer();
        box.AddChild(_roomBox);
        _roomBox.AddChild(new Label { Text = "Name" });
        _roomName = new LineEdit { PlaceholderText = Room.DefaultName, SelectAllOnFocus = true };
        _roomName.TextSubmitted += _ => { CommitRoomName(); _roomName.ReleaseFocus(); };
        _roomName.FocusExited += CommitRoomName;
        _roomBox.AddChild(_roomName);
        _roomBox.AddChild(new Label { Text = "Bodenbelag" });
        _roomFloor = MaterialOptions(MaterialCatalog.Floors);
        _roomFloor.ItemSelected += i =>
        {
            if (!_updating && _context.SelectedRoomPoint is { } point)
                _context.Execute(new SetRoomFloorMaterialCommand(_context.Project, _context.LevelId, point, MaterialCatalog.Floors[(int)i].Key));
        };
        _roomBox.AddChild(_roomFloor);

        _zoneBox = new VBoxContainer();
        box.AddChild(_zoneBox);
        _zoneBox.AddChild(new Label { Text = "Höhe über Fußboden" });
        _zoneHeight = new SpinBox
        {
            MinValue = -EditorContext.MaxZoneHeight, MaxValue = EditorContext.MaxZoneHeight, Step = 10, Suffix = "mm",
            TooltipText = "Auch per Mausrad über der Zone: ±10 mm, mit Shift ±100 mm",
        };
        _zoneHeight.ValueChanged += v =>
        {
            if (_updating) return;
            if (_context.SelectedZoneId is null) _context.NewZoneHeight = (int)Math.Round(v);
            else _context.SetSelectedZoneHeight((int)Math.Round(v));
        };
        _zoneBox.AddChild(_zoneHeight);
        _zoneEdgeLabel = new Label { Text = "Kante" };
        _zoneBox.AddChild(_zoneEdgeLabel);
        _zoneEdge = new OptionButton();
        _zoneEdge.AddItem("Stufen", (int)EdgeStyle.Steps);
        _zoneEdge.AddItem("Senkrechte Kante", (int)EdgeStyle.Wall);
        _zoneEdge.ItemSelected += OnZoneEdgeSelected;
        _zoneBox.AddChild(_zoneEdge);
        _zoneMaterial = new OptionButton();
        _zoneMaterial.AddItem("Belag wie der Raum", 0);
        for (var i = 0; i < MaterialCatalog.Floors.Count; i++) _zoneMaterial.AddItem(MaterialCatalog.Floors[i].Name, i + 1);
        _zoneMaterial.ItemSelected += i =>
        {
            if (_updating || _context.SelectedZoneId is not { } zoneId) return;
            var key = i == 0 ? "" : MaterialCatalog.Floors[(int)i - 1].Key;
            _context.Execute(new SetFloorZoneCommand(_context.Project, _context.LevelId, zoneId, material: key));
        };
        _zoneBox.AddChild(_zoneMaterial);

        _openingBox = new VBoxContainer();
        box.AddChild(_openingBox);
        _openingKind = new OptionButton();
        _openingKind.AddItem("Tür", (int)OpeningKind.Door);
        _openingKind.AddItem("Durchgang (ohne Tür)", (int)OpeningKind.Passage);
        _openingKind.AddItem("Garagentor", (int)OpeningKind.Gate);
        _openingKind.ItemSelected += i => SetOpening(kind: (OpeningKind)_openingKind.GetItemId((int)i));
        _openingBox.AddChild(_openingKind);
        _doorStyleBox = new VBoxContainer();
        _openingBox.AddChild(_doorStyleBox);
        _doorStyleBox.AddChild(new Label { Text = "Türart" });
        _doorStyle = new OptionButton();
        _doorStyle.AddItem("Drehtür (einflügelig)", (int)DoorStyle.Single);
        _doorStyle.AddItem("Doppeltür (zweiflügelig)", (int)DoorStyle.Double);
        _doorStyle.AddItem("Schiebetür vor der Wand", (int)DoorStyle.Sliding);
        _doorStyle.AddItem("Schiebetür in der Wand", (int)DoorStyle.Pocket);
        _doorStyle.AddItem("Pendeltür (schwingt in beide Richtungen)", (int)DoorStyle.Swing);
        _doorStyle.ItemSelected += i => OnDoorStyleSelected((DoorStyle)_doorStyle.GetItemId((int)i));
        _doorStyleBox.AddChild(_doorStyle);
        _doorGlazed = new CheckBox { Text = "Mit Glaseinsatz", TooltipText = "Türblatt mit Glasscheibe (3D-Ansicht)" };
        _doorGlazed.Toggled += on => SetOpening(glazed: on);
        _doorStyleBox.AddChild(_doorGlazed);
        _openingFormatLabel = new Label { Text = "Format (Rohbaumaß)" };
        _openingBox.AddChild(_openingFormatLabel);
        _openingFormat = new OptionButton();
        _openingFormat.ItemSelected += OnOpeningFormatSelected;
        _openingBox.AddChild(_openingFormat);
        _openingWidth = OpeningSpin("Breite", 300, 6000, v => SetOpening(width: v));
        _openingHeight = OpeningSpin("Höhe", 200, 4000, v => SetOpening(height: v));
        _openingSillLabel = new Label { Text = "Brüstungshöhe" };
        _openingBox.AddChild(_openingSillLabel);
        _openingSill = new SpinBox { MinValue = 0, MaxValue = 3000, Step = 10, Suffix = "mm" };
        _openingSill.ValueChanged += v => { if (!_updating) SetOpening(sill: (int)Math.Round(v)); };
        _openingBox.AddChild(_openingSill);
        _doorButtons = new HBoxContainer();
        _openingBox.AddChild(_doorButtons);
        var swing = new Button { Text = "Aufschlag", TooltipText = "Tür zur anderen Wandseite öffnen", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        swing.Pressed += () => { if (_context.SelectedOpening is { } o) SetOpening(flip: !o.Flip); };
        _doorHinge = new Button { Text = "Anschlag", TooltipText = "Band (Scharnier) auf die andere Seite", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _doorHinge.Pressed += () => { if (_context.SelectedOpening is { } o) SetOpening(hingeAtB: !o.HingeAtB); };
        _doorButtons.AddChild(swing);
        _doorButtons.AddChild(_doorHinge);

        _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(_info);

        _thicknessBox = new VBoxContainer();
        box.AddChild(_thicknessBox);
        _thicknessLabel = new Label();
        _thicknessBox.AddChild(_thicknessLabel);
        _thickness = new SpinBox { MinValue = 50, MaxValue = 1000, Step = 5, Suffix = "mm" };
        _thickness.ValueChanged += OnThicknessChanged;
        _thicknessBox.AddChild(_thickness);
        var presets = new HBoxContainer();
        _thicknessBox.AddChild(presets);
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            var b = new Button { FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            b.Pressed += () => ApplyPreset(_settings.WallPresets[index]);
            _presetButtons[i] = b;
            presets.AddChild(b);
        }
        var editPresets = new Button
        {
            Text = "✎", ToggleMode = true, FocusMode = FocusModeEnum.None,
            TooltipText = "Vorgaben anpassen (gelten für alle Projekte)",
        };
        presets.AddChild(editPresets);
        _presetEdit = new VBoxContainer { Visible = false };
        _thicknessBox.AddChild(_presetEdit);
        _presetEdit.AddChild(new Label { Text = "Vorgaben für die drei Schaltflächen" });
        var presetRow = new HBoxContainer();
        _presetEdit.AddChild(presetRow);
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            var spin = new SpinBox { MinValue = 50, MaxValue = 1000, Step = 5, Suffix = "mm", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            spin.ValueChanged += v =>
            {
                if (_updating) return;
                _settings.WallPresets[index] = (int)Math.Round(v);
                _settings.Save();
                UpdatePresetButtons();
            };
            _presetSpins[i] = spin;
            presetRow.AddChild(spin);
        }
        editPresets.Toggled += on => _presetEdit.Visible = on;
        UpdatePresetButtons();
        _wallAlignLabel = new Label { Text = "Lage zur Linie" };
        _thicknessBox.AddChild(_wallAlignLabel);
        _wallAlign = new OptionButton { TooltipText = "Auf welcher Seite der gezeichneten Linie die Wand liegt. Bei „links“/„rechts“ bleibt die Linie eine Wandkante, auch wenn die Wand dicker wird." };
        for (var i = 0; i < 3; i++) _wallAlign.AddItem("", i);
        _wallAlign.ItemSelected += OnWallAlignSelected;
        _thicknessBox.AddChild(_wallAlign);
        _thickenBox = new VBoxContainer();
        _thicknessBox.AddChild(_thickenBox);
        _thickenBox.AddChild(new Label
        {
            Text = "Einseitig dicker (z. B. Vorbau für Leitungen)", AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        var thickenRow = new HBoxContainer();
        _thickenBox.AddChild(thickenRow);
        _thickenBy = new SpinBox
        {
            MinValue = -500, MaxValue = 1000, Step = 5, Value = 100, Suffix = "mm", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TooltipText = "Um so viel wird die Wand auf der gewählten Seite dicker (negativ: dünner); die andere Seite bleibt.",
        };
        thickenRow.AddChild(_thickenBy);
        foreach (var (text, left) in new[] { ("Links", true), ("Rechts", false) })
        {
            var button = new Button
            {
                Text = text, FocusMode = FocusModeEnum.None,
                TooltipText = $"Wand {(left ? "links" : "rechts")} der Pfeilrichtung dicker machen",
            };
            button.Pressed += () =>
            {
                if (_context.SelectedWallId is not { } id) return;
                if (!_context.Stack.Execute(new ThickenWallCommand(_context.Project, _context.LevelId, id, (int)Math.Round(_thickenBy.Value), left)))
                    Refresh();
            };
            thickenRow.AddChild(button);
        }
        _loadBearing = new CheckBox
        {
            Text = "Tragende Wand", FocusMode = FocusModeEnum.None,
            TooltipText = "Tragende Wände werden dunkel gezeichnet und beim Anlegen eines Geschosses darüber übernommen.",
        };
        _loadBearing.Toggled += OnLoadBearingToggled;
        _thicknessBox.AddChild(_loadBearing);
        _toRoof = new CheckBox
        {
            Text = "Bis unters Dach", FocusMode = FocusModeEnum.None,
            TooltipText = "Unter einem Dach reicht die Wand bis zur Dachunterseite (Giebel, Kniestock, hohe Seite eines Pultdachs).",
        };
        _toRoof.Toggled += on =>
        {
            if (!_updating && _context.SelectedWallId is { } id)
                _context.Execute(new SetWallToRoofCommand(_context.Project, _context.LevelId, [id], on));
        };
        _thicknessBox.AddChild(_toRoof);
        _locked = new CheckBox
        {
            Text = "Fixiert (nicht verschiebbar)", FocusMode = FocusModeEnum.None,
            TooltipText = "Die Wand und ihre Endpunkte lassen sich nicht mehr verschieben; Dicke usw. bleiben änderbar.",
        };
        _locked.Toggled += on =>
        {
            if (!_updating && _context.SelectedWallId is { } id)
                _context.Execute(new SetWallLockedCommand(_context.Project, _context.LevelId, [id], on));
        };
        _thicknessBox.AddChild(_locked);
        _wallMaterialLabel = new Label { Text = "Oberfläche (3D)" };
        _thicknessBox.AddChild(_wallMaterialLabel);
        _wallMaterial = MaterialOptions(MaterialCatalog.Walls);
        _wallMaterial.ItemSelected += i =>
        {
            if (!_updating && _context.SelectedWallId is { } id)
                _context.Execute(new SetWallMaterialCommand(_context.Project, _context.LevelId, [id], MaterialCatalog.Walls[(int)i].Key));
        };
        _thicknessBox.AddChild(_wallMaterial);
        _wallAngleLabel = new Label();
        _thicknessBox.AddChild(_wallAngleLabel);
        _wallAngle = new SpinBox
        {
            MinValue = 0, MaxValue = 360, Step = 0.5, Suffix = "°", AllowGreater = false,
            TooltipText = "Die Wand dreht sich um den Knoten an der Nachbarwand; ihre Länge bleibt, Wände am anderen Ende gehen mit.",
        };
        _wallAngle.ValueChanged += OnWallAngleChanged;
        _thicknessBox.AddChild(_wallAngle);

        _roofBox = new VBoxContainer();
        box.AddChild(_roofBox);
        _roofBox.AddChild(new Label { Text = "Form" });
        _roofKind = new OptionButton();
        foreach (var kind in new[] { RoofKind.Gable, RoofKind.Hip, RoofKind.Shed, RoofKind.Flat })
            _roofKind.AddItem(Roof.KindName(kind), (int)kind);
        _roofKind.ItemSelected += i => EditRoof(r => r with { Kind = (RoofKind)_roofKind.GetItemId((int)i) }, "Dachform ändern");
        _roofBox.AddChild(_roofKind);
        _roofPitchLabel = new Label { Text = "Neigung" };
        _roofBox.AddChild(_roofPitchLabel);
        _roofPitch = new SpinBox { MinValue = Roof.MinPitch, MaxValue = Roof.MaxPitch, Step = 1, Suffix = "°" };
        _roofPitch.ValueChanged += v => EditRoof(r => r with { Pitch = (int)Math.Round(v) }, "Dachneigung ändern");
        _roofBox.AddChild(_roofPitch);
        _roofExtras = new VBoxContainer();
        _roofBox.AddChild(_roofExtras);
        _roofExtras.AddChild(new Label { Text = "Dachüberstand" });
        _roofOverhang = new SpinBox { MinValue = 0, MaxValue = Roof.MaxOverhang, Step = 50, Suffix = "mm" };
        _roofOverhang.ValueChanged += v => EditRoof(r => r with { Overhang = (int)Math.Round(v) }, "Dachüberstand ändern");
        _roofExtras.AddChild(_roofOverhang);
        _roofExtras.AddChild(new Label { Text = "Kniestock (Traufe über Wandoberkante)" });
        _roofKneeWall = new SpinBox { MinValue = 0, MaxValue = Roof.MaxKneeWall, Step = 50, Suffix = "mm" };
        _roofKneeWall.ValueChanged += v => EditRoof(r => r with { KneeWall = (int)Math.Round(v) }, "Kniestock ändern");
        _roofExtras.AddChild(_roofKneeWall);
        var roofButtons = new HBoxContainer();
        _roofExtras.AddChild(roofButtons);
        _roofTurn = new Button { Text = "First drehen", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _roofTurn.Pressed += () => EditRoof(r => r with { RidgeAlongY = !r.RidgeAlongY }, "First drehen");
        _roofFlip = new Button { Text = "Gefälle umkehren", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _roofFlip.Pressed += () => EditRoof(r => r with { Flip = !r.Flip }, "Pultdach umkehren");
        roofButtons.AddChild(_roofTurn);
        roofButtons.AddChild(_roofFlip);

        _stairBox = new VBoxContainer();
        box.AddChild(_stairBox);
        _stairBox.AddChild(new Label { Text = "Breite" });
        _stairWidth = new SpinBox { MinValue = StairLayout.MinWidth, MaxValue = 3000, Step = 10, Suffix = "mm" };
        _stairWidth.ValueChanged += OnStairWidthChanged;
        _stairBox.AddChild(_stairWidth);
        _stairFloating = new CheckBox
        {
            Text = "Freitragend (nur Stufen)",
            TooltipText = "Nur Trittstufen ohne Unterbau, z. B. an der Wand befestigt. Mehrere Treppen lassen sich so übereinander planen.",
        };
        _stairFloating.Toggled += OnStairFloatingToggled;
        _stairBox.AddChild(_stairFloating);
        BuildStairEdit();

        _pipeBox = new VBoxContainer();
        box.AddChild(_pipeBox);
        _pipeBox.AddChild(new Label { Text = "Art" });
        _pipeKind = new OptionButton();
        foreach (var kind in Enum.GetValues<PipeKind>()) _pipeKind.AddItem(Pipe.Name(kind), (int)kind);
        _pipeKind.ItemSelected += OnPipeKindSelected;
        _pipeBox.AddChild(_pipeKind);

        _furnitureBox = new VBoxContainer();
        box.AddChild(_furnitureBox);
        _furnitureWidth = FurnitureSpin("Breite", (f, v) => f with { Width = v }, "Möbelbreite ändern");
        _furnitureDepth = FurnitureSpin("Tiefe", (f, v) => f with { Depth = v }, "Möbeltiefe ändern");
        _furnitureHeight = FurnitureSpin("Höhe", (f, v) => f with { Height = v }, "Möbelhöhe ändern");
        _furnitureBox.AddChild(new Label { Text = "Drehung (gegen den Uhrzeigersinn)" });
        _furnitureRotation = new SpinBox
        {
            MinValue = -1, MaxValue = 360, Step = 1, Suffix = "°",
            TooltipText = "Auch per Mausrad über dem Möbel: 15°-Schritte, mit Shift 1°",
        };
        _furnitureRotation.ValueChanged += v => EditFurniture(f => f with { Rotation = Furniture.NormalizeRotation((int)Math.Round(v)) }, "Möbel drehen");
        _furnitureBox.AddChild(_furnitureRotation);
        var furnitureButtons = new HBoxContainer();
        _furnitureBox.AddChild(furnitureButtons);
        var turn = new Button { Text = "90° drehen", TooltipText = "Q (Shift+Q: andersherum)", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        turn.Pressed += () => _context.RotateSelectedFurniture(90);
        var original = new Button { Text = "Originalgröße", TooltipText = "Maße aus dem Katalog bzw. dem 3D-Modell", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        original.Pressed += () =>
        {
            if (_context.SelectedFurniture is not { } f) return;
            var (w, d, h) = _furnitureTool.DefaultSize(f.Type);
            EditFurniture(x => x with { Width = w, Depth = d, Height = h }, "Originalgröße");
        };
        furnitureButtons.AddChild(turn);
        furnitureButtons.AddChild(original);

        _libraryBox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        box.AddChild(_libraryBox);
        _library = new Tree
        {
            HideRoot = true, SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 300),
            FocusMode = FocusModeEnum.None,
            TooltipText = "Auswählen und im Grundriss klicken – oder in den Grundriss ziehen",
        };
        _library.ItemMouseSelected += (_, _) =>
        {
            if (_library.GetSelected()?.GetMetadata(0).AsString() is { Length: > 0 } type) _furnitureTool.Type = type;
        };
        _library.SetDragForwarding(Callable.From<Vector2, Variant>(LibraryDragData), Callable.From<Vector2, Variant, bool>((_, _) => false),
            Callable.From<Vector2, Variant>((_, _) => { }));
        _libraryBox.AddChild(_library);
        var import = new Button { Text = "Eigenes Modell importieren …", FocusMode = FocusModeEnum.None, TooltipText = "3D-Modell im glTF-Binärformat (.glb), z. B. aus Blender oder SketchUp-Export" };
        import.Pressed += ImportModel;
        _libraryBox.AddChild(import);
        _libraryBox.AddChild(new Label
        {
            Text = "Eigene Modelle liegen in der Möbel-Bibliothek und stehen in allen Projekten zur Verfügung.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.6f),
        });
        FillLibrary();

        _groupBox = new VBoxContainer();
        box.AddChild(_groupBox);
        Button GroupButton(string text, string tooltip, Action action)
        {
            var b = new Button { Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None };
            b.Pressed += action;
            _groupBox.AddChild(b);
            return b;
        }
        GroupButton("Kopieren (Strg+C)", "Strg+V fügt die Kopie am Mauszeiger ein, auch in einem anderen Geschoss", () => _context.CopySelection());
        GroupButton("Duplizieren (Strg+D)", "Kopie 1 m nach rechts unten versetzt", () => _context.DuplicateSelection());
        _groupBox.AddChild(new Label { Text = "In anderes Geschoss kopieren (gleiche Stelle)", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var copyRow = new HBoxContainer();
        _groupTargetLevel = new OptionButton { FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        copyRow.AddChild(_groupTargetLevel);
        var copyToLevel = new Button { Text = "Kopieren", FocusMode = FocusModeEnum.None };
        copyToLevel.Pressed += () =>
        {
            if (_groupTargetLevel.Selected >= 0 && _groupTargetLevel.GetItemMetadata(_groupTargetLevel.Selected).AsString() is { Length: > 0 } id)
                _context.CopySelectionToLevel(id);
        };
        copyRow.AddChild(copyToLevel);
        _groupBox.AddChild(copyRow);
        GroupButton("Löschen (Entf)", "Alle ausgewählten Elemente löschen", _context.DeleteSelection);

        _levelBox = new VBoxContainer();
        box.AddChild(_levelBox);
        _levelBox.AddChild(new Label { Text = "Geschossname" });
        _levelName = new LineEdit { SelectAllOnFocus = true };
        _levelName.TextSubmitted += _ => { CommitLevelName(); _levelName.ReleaseFocus(); };
        _levelName.FocusExited += CommitLevelName;
        _levelBox.AddChild(_levelName);
        _levelBox.AddChild(new Label { Text = "Raumhöhe (Wandhöhe)" });
        _levelWallHeight = new SpinBox { MinValue = 1800, MaxValue = 6000, Step = 10, Suffix = "mm" };
        _levelWallHeight.ValueChanged += v => SetLevel(wallHeight: (int)Math.Round(v));
        _levelBox.AddChild(_levelWallHeight);
        _levelBox.AddChild(new Label { Text = "Deckenstärke" });
        _levelSlab = new SpinBox { MinValue = 0, MaxValue = 600, Step = 10, Suffix = "mm" };
        _levelSlab.ValueChanged += v => SetLevel(slab: (int)Math.Round(v));
        _levelBox.AddChild(_levelSlab);
        _levelDelete = new Button { Text = "Geschoss löschen", FocusMode = FocusModeEnum.None };
        _levelDelete.Pressed += () => _context.Execute(new DeleteLevelCommand(_context.Project, _context.LevelId));
        _levelBox.AddChild(_levelDelete);
        _levelBox.AddChild(new Label { Text = "Nordrichtung (ganzes Haus)" });
        _northAngle = new SpinBox
        {
            MinValue = -1, MaxValue = 360, Step = 1, CustomArrowStep = 5, Suffix = "°", Rounded = true,
            TooltipText = "Wohin Norden im Grundriss zeigt: 0° = nach oben, positive Werte drehen gegen den Uhrzeigersinn. Bestimmt den Sonnenstand im 3D.",
        };
        _northAngle.ValueChanged += v =>
        {
            if (_updating) return;
            var angle = (((int)Math.Round(v)) % 360 + 360) % 360; // −1 and 360 wrap around
            _context.Execute(new SetNorthAngleCommand(_context.Project, angle));
            if ((int)Math.Round(v) != angle) Refresh();
        };
        _levelBox.AddChild(_northAngle);

        Refresh();
    }

    /// <summary>
    /// The active tool: with nothing selected the panel shows its settings for new elements (wall thickness, door
    /// format, zone height …; the furniture tool shows the library), the select tool shows the level.
    /// </summary>
    public ToolKind ActiveTool
    {
        get => _activeTool;
        set
        {
            _activeTool = value;
            Refresh();
        }
    }

    private void FillLibrary()
    {
        if (_library is null) return;
        _library.Clear();
        var root = _library.CreateItem();
        void Category(string name, IEnumerable<(string Type, string Name)> items)
        {
            var list = items.ToList();
            if (list.Count == 0) return;
            var header = _library.CreateItem(root);
            header.SetText(0, name);
            header.SetSelectable(0, false);
            header.SetCustomColor(0, new Color(1, 1, 1, 0.6f));
            foreach (var (type, label) in list)
            {
                var item = _library.CreateItem(header);
                item.SetText(0, label);
                item.SetMetadata(0, type);
            }
        }
        foreach (var group in FurnitureCatalog.All.GroupBy(t => t.Category))
            Category(group.Key, group.Select(t => (t.Key, $"{t.Name}  ({t.Width / 10} × {t.Depth / 10})")));
        Category("Eigene Modelle", _models.Models.Select(m => (Furniture.ImportedPrefix + m, Path.GetFileNameWithoutExtension(m))));
    }

    private Variant LibraryDragData(Vector2 at)
    {
        if (_library.GetItemAtPosition(at)?.GetMetadata(0).AsString() is not { Length: > 0 } type) return default;
        _library.SetDragPreview(new Label { Text = FurnitureTool.Name(type) });
        return type;
    }

    private void ImportModel()
    {
        var dialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true, Title = "3D-Modell importieren", Filters = ["*.glb ; glTF-Binärdatei"],
        };
        dialog.FileSelected += path =>
        {
            try
            {
                var name = _models.Import(path);
                _furnitureTool.Type = Furniture.ImportedPrefix + name;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                var error = new AcceptDialog { Title = "Import fehlgeschlagen", DialogText = e.Message };
                AddChild(error);
                error.PopupCentered();
            }
            dialog.QueueFree();
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(800, 500));
    }

    private SpinBox FurnitureSpin(string label, Func<Furniture, int, Furniture> change, string description)
    {
        _furnitureBox.AddChild(new Label { Text = label });
        var spin = new SpinBox { MinValue = Furniture.MinSize, MaxValue = Furniture.MaxSize, Step = 10, Suffix = "mm" };
        spin.ValueChanged += v => EditFurniture(f => change(f, (int)Math.Round(v)), description);
        _furnitureBox.AddChild(spin);
        return spin;
    }

    private void EditFurniture(Func<Furniture, Furniture> change, string description)
    {
        if (_updating || _context.SelectedFurniture is not { } f) return;
        if (!_context.Stack.Execute(new SetFurnitureCommand(_context.Project, _context.LevelId, change(f), description))) Refresh();
    }

    /// <summary>Puts the keyboard focus into the room name field (double click on a room).</summary>
    public void FocusRoomName()
    {
        if (_roomBox.Visible) _roomName.GrabFocus();
    }

    /// <summary>Thick walls (from 17,5 cm) are load-bearing by default when a preset is picked for new walls.</summary>
    private void ApplyPreset(int value)
    {
        _thickness.Value = value;
        if (_context.SelectedWallId is null) _loadBearing.ButtonPressed = value >= 175;
    }

    private void UpdatePresetButtons()
    {
        for (var i = 0; i < 3; i++)
        {
            var t = _settings.WallPresets[i];
            _presetButtons[i].Text = $"{t / 10.0:0.#} cm";
            _presetButtons[i].TooltipText = t >= 175 ? "tragend (Außenwand)" : "nicht tragend (Innenwand)";
            _presetSpins[i].SetValueNoSignal(t);
        }
    }

    /// <summary>Texts of the alignment choice: for a selected wall, for the wall tool, for the room tool.</summary>
    private void FillWallAlign(string center, string left, string right, int selected)
    {
        _wallAlign.SetItemText(0, center);
        _wallAlign.SetItemText(1, left);
        _wallAlign.SetItemText(2, right);
        _wallAlign.Select(selected);
    }

    private void OnWallAlignSelected(long index)
    {
        if (_updating) return;
        var i = (int)index;
        if (_context.SelectedWallId is { } wallId)
            _context.Execute(new SetWallAlignCommand(_context.Project, _context.LevelId, [wallId], (WallAlign)i));
        else if (_activeTool == ToolKind.Room)
            _context.NewRectangleAlign = (RectangleAlign)i;
        else
            _context.NewWallAlign = (WallAlign)i;
    }

    private void OnOpeningFormatSelected(long index)
    {
        if (_updating) return;
        var id = _openingFormat.GetItemId((int)index);
        if (id < 0) return; // "Eigene Maße"
        var kind = _context.SelectedOpening?.Kind ?? _context.NewDoorKind;
        var gate = kind == OpeningKind.Gate;
        var (w, h) = FormatsFor(kind, _context.SelectedOpening?.Style ?? _context.NewDoorStyle)[id];
        if (_context.SelectedOpeningId is not null) SetOpening(width: w, height: h);
        else if (gate) (_context.NewGateWidth, _context.NewGateHeight) = (w, h);
        else (_context.NewDoorWidth, _context.NewDoorHeight) = (w, h);
        Refresh();
    }

    private static (int Width, int Height)[] FormatsFor(OpeningKind kind, DoorStyle style) =>
        kind == OpeningKind.Gate ? GateFormats : style == DoorStyle.Double ? DoubleDoorFormats : DoorFormats;

    /// <summary>
    /// New door style; a double door gets a double door width, back to one leaf the standard width (sliding doors keep
    /// theirs).
    /// </summary>
    private void OnDoorStyleSelected(DoorStyle style)
    {
        if (_updating) return;
        var width = _context.SelectedOpening?.Width ?? _context.NewDoorWidth;
        int? newWidth = style == DoorStyle.Double && width < 1200 ? Opening.DefaultDoubleDoorWidth
            : style is DoorStyle.Single or DoorStyle.Swing && width >= 1200 ? Opening.DefaultDoorWidth
            : null;
        SetOpening(width: newWidth, style: style);
        Refresh();
    }

    private void FillOpeningFormats(OpeningKind kind, int width, int height, DoorStyle style)
    {
        _openingFormat.Clear();
        var formats = FormatsFor(kind, style);
        var selected = -1;
        for (var i = 0; i < formats.Length; i++)
        {
            var (w, h) = formats[i];
            _openingFormat.AddItem($"{w / 10.0:0.#} × {h / 10.0:0.#} cm", i);
            if (w == width && h == height) selected = i;
        }
        _openingFormat.AddItem("Eigene Maße", -1);
        _openingFormat.Select(selected >= 0 ? selected : formats.Length);
    }

    /// <summary>
    /// The node a wall turns around when its angle is edited: one where exactly one other wall joins (that wall is the
    /// reference for the angle); otherwise node A with an absolute direction.
    /// </summary>
    private (string Pivot, Wall? Neighbour) WallAnglePivot(Wall wall)
    {
        var level = _context.Level;
        foreach (var node in new[] { wall.A, wall.B })
        {
            var others = level.WallsAt(node).Where(w => w.Id != wall.Id).ToList();
            if (others.Count == 1) return (node, others[0]);
        }
        return (wall.A, null);
    }

    private void OnWallAngleChanged(double value)
    {
        if (_updating || _context.SelectedWallId is not { } id || _context.Level.FindWall(id) is not { } wall) return;
        var (pivot, neighbour) = WallAnglePivot(wall);
        var direction = neighbour is null ? value : SetWallDirectionCommand.Direction(_context.Level, neighbour, pivot) + value;
        if (!_context.Stack.Execute(new SetWallDirectionCommand(_context.Project, _context.LevelId, id, pivot, direction))) Refresh();
    }

    private void OnLoadBearingToggled(bool on)
    {
        if (_updating) return;
        if (_context.SelectedWallId is { } wallId)
            _context.Execute(new SetWallLoadBearingCommand(_context.Project, _context.LevelId, [wallId], on));
        else
            _context.NewWallLoadBearing = on;
    }

    private void OnStairWidthChanged(double value)
    {
        if (_updating) return;
        var width = (int)Math.Round(value);
        if (_context.SelectedStairId is { } id)
        {
            if (!_context.Stack.Execute(new EditStairCommand(_context.Project, _context.LevelId, id, width: width))) Refresh();
        }
        else
        {
            _context.StairWidth = width;
        }
    }

    private static OptionButton MaterialOptions(IReadOnlyList<MaterialInfo> materials)
    {
        var options = new OptionButton();
        for (var i = 0; i < materials.Count; i++) options.AddItem(materials[i].Name, i);
        return options;
    }

    private static int IndexOf(IReadOnlyList<MaterialInfo> materials, string key)
    {
        for (var i = 0; i < materials.Count; i++) if (materials[i].Key == key) return i;
        return -1;
    }

    private void OnPipeKindSelected(long index)
    {
        if (_updating) return;
        var kind = (PipeKind)_pipeKind.GetItemId((int)index);
        _context.NewPipeKind = kind;
        if (_context.SelectedPipeId is { } id)
        {
            if (!_context.Stack.Execute(new SetPipeKindCommand(_context.Project, _context.LevelId, id, kind))) Refresh();
        }
        else
        {
            Refresh(); // the tool hint and preview colour follow the kind
        }
    }

    /// <summary>Buttons to mirror, reverse, rotate and add landings, and per landing the step it lies after.</summary>
    private void BuildStairEdit()
    {
        _stairEdit = new VBoxContainer();
        _stairBox.AddChild(_stairEdit);
        var row = new HBoxContainer();
        _stairEdit.AddChild(row);
        Button StairButton(string text, string tooltip, Func<IReadOnlyList<Point2>, int, IReadOnlyList<Point2>?> change, string description)
        {
            var button = new Button { Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            button.Pressed += () =>
            {
                if (_context.Level.FindStair(_context.SelectedStairId ?? "") is { } s && change(s.Path, s.Width) is { } path)
                    EditStairPath(path, description);
            };
            return button;
        }
        row.AddChild(StairButton("Spiegeln", "Treppe zur anderen Seite abknicken lassen (L, U)", (p, _) => StairLayout.Mirror(p), "Treppe spiegeln"));
        row.AddChild(StairButton("Umkehren", "Laufrichtung umdrehen: unten und oben tauschen", (p, _) => StairLayout.Reverse(p), "Treppe umkehren"));
        row.AddChild(StairButton("Drehen", "Um 90° drehen", (p, _) => StairLayout.Rotate(p), "Treppe drehen"));
        _stairLanding = StairButton("Zwischenpodest einfügen", "Podest in der Mitte der geraden Treppe; die Treppe wird um die Podesttiefe länger",
            (p, w) => StairLayout.AddLanding(p, w), "Zwischenpodest einfügen");
        _stairEdit.AddChild(_stairLanding);
        for (var i = 0; i < _landingRows.Length; i++)
        {
            var landing = i + 1;
            _landingRows[i] = new HBoxContainer();
            _stairEdit.AddChild(_landingRows[i]);
            _landingLabels[i] = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _landingRows[i].AddChild(_landingLabels[i]);
            _landingSteps[i] = new SpinBox { MinValue = 1, MaxValue = 30, Step = 1, TooltipText = "Stufen vor dem Podest – das Podest wandert die Treppe hinauf oder hinunter" };
            _landingSteps[i].ValueChanged += v => OnLandingStepsChanged(landing, (int)Math.Round(v));
            _landingRows[i].AddChild(_landingSteps[i]);
            var remove = new Button { Text = "✕", TooltipText = "Zwischenpodest entfernen", FocusMode = FocusModeEnum.None };
            remove.Pressed += () =>
            {
                if (_context.Level.FindStair(_context.SelectedStairId ?? "") is { } s && StairLayout.RemoveLanding(s.Path, landing, s.Width) is { } path)
                    EditStairPath(path, "Zwischenpodest entfernen");
            };
            _landingRows[i].AddChild(remove);
        }
    }

    private void ShowStairEdit(StairGeometry stair)
    {
        _stairEdit.Visible = true;
        var path = stair.Stair.Path;
        _stairLanding.Visible = path.Count == 2;
        var below = 0;
        for (var i = 0; i < _landingRows.Length; i++)
        {
            var landing = i + 1;
            _landingRows[i].Visible = landing < path.Count - 1;
            if (!_landingRows[i].Visible) continue;
            below += stair.FlightTreads[i];
            var straight = StairLayout.IsStraight(path, landing);
            _landingLabels[i].Text = (straight ? "Zwischenpodest" : "Podest") + (path.Count > 3 ? $" {landing}" : "") + " nach Stufe";
            _landingSteps[i].MaxValue = below + stair.FlightTreads[i + 1] - 1;
            _landingSteps[i].Value = below;
            _landingRows[i].GetChild<Button>(2).Visible = straight;
        }
    }

    /// <summary>Moves landing <paramref name="landing"/> so that it lies after <paramref name="steps"/> treads.</summary>
    private void OnLandingStepsChanged(int landing, int steps)
    {
        if (_updating || _context.Stairs.FirstOrDefault(s => s.Stair.Id == _context.SelectedStairId) is not { } stair) return;
        var below = stair.FlightTreads.Take(landing).Sum();
        if (steps == below) return;
        var depth = _context.Project.Settings.Tread;
        if (StairLayout.MoveLanding(stair.Stair.Path, landing, (steps - below) * depth) is { } path)
            EditStairPath(path, "Podest verschieben");
    }

    private void EditStairPath(IReadOnlyList<Point2> path, string description)
    {
        if (_context.SelectedStairId is not { } id) return;
        if (!_context.Stack.Execute(new EditStairCommand(_context.Project, _context.LevelId, id, path: path, description: description)))
            Refresh(); // e.g. a flight would get too short
    }

    private void OnStairFloatingToggled(bool on)
    {
        if (_updating) return;
        if (_context.SelectedStairId is { } id)
        {
            if (!_context.Stack.Execute(new EditStairCommand(_context.Project, _context.LevelId, id, floating: on))) Refresh();
        }
        else
        {
            _context.NewStairFloating = on;
        }
    }

    private void SetLevel(int? wallHeight = null, int? slab = null)
    {
        if (_updating) return;
        _context.Execute(new SetLevelCommand(_context.Project, _context.LevelId, wallHeight: wallHeight, slabThickness: slab));
    }

    private void CommitLevelName()
    {
        if (_updating || _levelName.Text.Trim() == _context.Level.Name || _levelName.Text.Trim().Length == 0) return;
        _context.Execute(new SetLevelCommand(_context.Project, _context.LevelId, name: _levelName.Text));
    }

    private void Refresh()
    {
        if (_title is null) return;
        _updating = true;
        var level = _context.Level;
        _roomBox.Visible = false;
        _zoneBox.Visible = false;
        _openingBox.Visible = false;
        _stairBox.Visible = false;
        _stairEdit.Visible = false;
        _levelBox.Visible = false;
        _groupBox.Visible = false;
        _roofBox.Visible = false;
        _furnitureBox.Visible = false;
        _pipeBox.Visible = false;
        _pipeKind.Select(_pipeKind.GetItemIndex((int)_context.NewPipeKind));
        _libraryBox.Visible = false;
        _toRoof.Visible = false;
        _locked.Visible = false;
        _thickenBox.Visible = false;
        _wallMaterialLabel.Visible = _wallMaterial.Visible = false;
        _zoneMaterial.Visible = false;
        _wallAngleLabel.Visible = _wallAngle.Visible = false;
        _thicknessBox.Visible = false;
        _thicknessLabel.Text = "Wanddicke für neue Wände";
        _thickness.Value = _context.WallThickness;
        _loadBearing.ButtonPressed = _context.NewWallLoadBearing;
        _stairWidth.Value = _context.StairWidth;
        _stairFloating.ButtonPressed = _context.NewStairFloating;
        _openingKind.Visible = _openingFormatLabel.Visible = _openingFormat.Visible = false;
        _doorButtons.Visible = false;
        _doorStyleBox.Visible = false;
        _zoneEdgeLabel.Visible = _zoneEdge.Visible = true;
        _roofExtras.Visible = true;

        if (!_context.Group.IsEmpty)
        {
            ShowGroup(_context.Group);
            _zoneEdgeLabel.Visible = _zoneEdge.Visible = false;
            _roofExtras.Visible = false;
        }
        else if (_context.SelectedWallId is { } wallId && level.FindWall(wallId) is { } wall)
        {
            var a = level.GetNode(wall.A).Position;
            var b = level.GetNode(wall.B).Position;
            _title.Text = "Wand";
            _info.Text = $"Länge: {Format.Metres((a - b).Length)}";
            _thicknessBox.Visible = true;
            _thicknessLabel.Text = "Dicke";
            FillWallAlign("Mittig auf der Achse", "Links der Achse (Pfeilrichtung)", "Rechts der Achse (Pfeilrichtung)", (int)wall.Align);
            _thickness.Value = wall.Thickness;
            _loadBearing.ButtonPressed = wall.LoadBearing;
            _toRoof.Visible = true;
            _toRoof.ButtonPressed = wall.ToRoof;
            _thickenBox.Visible = true;
            _locked.Visible = true;
            _locked.ButtonPressed = wall.Locked;
            _wallMaterialLabel.Visible = _wallMaterial.Visible = true;
            _wallMaterial.Select(Math.Max(0, IndexOf(MaterialCatalog.Walls, wall.Material ?? MaterialCatalog.DefaultWall)));
            _wallAngleLabel.Visible = _wallAngle.Visible = true;
            var (pivot, neighbour) = WallAnglePivot(wall);
            var direction = SetWallDirectionCommand.Direction(level, wall, pivot);
            if (neighbour is not null)
            {
                _wallAngleLabel.Text = "Winkel zur Nachbarwand";
                var reference = SetWallDirectionCommand.Direction(level, neighbour, pivot);
                _wallAngle.Value = Math.Round(((direction - reference) % 360 + 360) % 360 * 2) / 2;
            }
            else
            {
                _wallAngleLabel.Text = "Richtung (0° = nach rechts)";
                _wallAngle.Value = Math.Round(direction * 2) / 2;
            }
            if (wall.ToRoof && _context.Roofs.Count == 0) _info.Text += "\nBis unters Dach wirkt erst unter einem Dach (Werkzeug A).";
        }
        else if (_context.SelectedPipe is { } pipe)
        {
            _title.Text = pipe.IsRiser ? "Fall-/Steigleitung" : "Leitung";
            _pipeBox.Visible = true;
            _thicknessBox.Visible = false;
            _pipeKind.Select(_pipeKind.GetItemIndex((int)pipe.Kind));
            var length = 0.0;
            for (var i = 1; i < pipe.Path.Count; i++) length += PointD.Distance(pipe.Path[i - 1].ToPointD(), pipe.Path[i].ToPointD());
            _info.Text = pipe.IsRiser
                ? "Geht senkrecht durchs Geschoss; darüber und darunter blass zu sehen."
                : $"Länge: {Format.Metres(length)}\nIn den Geschossen darüber und darunter blass zu sehen.";
        }
        else if (_context.SelectedFurniture is { } furniture)
        {
            _title.Text = furniture.DisplayName;
            _furnitureBox.Visible = true;
            _thicknessBox.Visible = false;
            _furnitureWidth.Value = furniture.Width;
            _furnitureDepth.Value = furniture.Depth;
            _furnitureHeight.Value = furniture.Height;
            _furnitureRotation.Value = furniture.Rotation;
            _info.Text = furniture.IsImported && !_models.Models.Contains(furniture.ModelFile!, StringComparer.OrdinalIgnoreCase)
                ? $"⚠ Modell „{furniture.ModelFile}“ fehlt in der Möbel-Bibliothek – es wird als Kiste gezeigt."
                : furniture.IsImported ? "Eigenes Modell" : FurnitureCatalog.Find(furniture.Type)?.Category ?? "";
        }
        else if (_context.SelectedRoof is { } roof)
        {
            var r = roof.Roof;
            _title.Text = Roof.KindName(r.Kind);
            _roofBox.Visible = true;
            _thicknessBox.Visible = false;
            _roofKind.Select(_roofKind.GetItemIndex((int)r.Kind));
            var pitched = r.Kind != RoofKind.Flat;
            _roofPitchLabel.Visible = _roofPitch.Visible = pitched;
            _roofPitch.Value = r.Pitch;
            _roofOverhang.Value = r.Overhang;
            _roofKneeWall.Value = r.KneeWall;
            _roofTurn.Visible = r.Kind is RoofKind.Gable or RoofKind.Shed;
            _roofFlip.Visible = r.Kind == RoofKind.Shed;
            _info.Text = $"Grundfläche: {Format.Metres(r.Width)} × {Format.Metres(r.Depth)}\n"
                + $"Traufe: {Format.Metres(roof.EaveMm)} über Fußboden\n"
                + (pitched ? $"First: {Format.Metres(roof.TopMm)} über Fußboden" : $"Oberkante: {Format.Metres(roof.TopMm)} über Fußboden");
        }
        else if (_context.Stairs.FirstOrDefault(s => s.Stair.Id == _context.SelectedStairId) is { } stair)
        {
            _title.Text = StairLayout.Shape(stair.Stair.Path) switch
            {
                StairShape.Straight => stair.Stair.Path.Count > 2 ? "Treppe (gerade, mit Podest)" : "Treppe (gerade)",
                StairShape.L => "Treppe (L)",
                StairShape.U => "Treppe (U)",
                _ => "Treppe (Z)",
            };
            _stairBox.Visible = true;
            ShowStairEdit(stair);
            _thicknessBox.Visible = false;
            _stairWidth.Value = stair.Stair.Width;
            _stairFloating.ButtonPressed = stair.Stair.Floating;
            var target = _context.Project.LevelAbove(level)?.Name ?? "(noch kein Geschoss darüber)";
            _info.Text = $"Nach: {target}\n{stair.Risers} Steigungen à {stair.RiserHeight:0} mm\nHöhe: {Format.Metres(stair.ClimbHeight)}"
                + (stair.Warning is { } warning ? $"\n⚠ {warning}" : "");
        }
        else if (_context.SelectedNodeId is { } nodeId && level.FindNode(nodeId) is { } node)
        {
            _title.Text = "Knoten";
            _info.Text = $"X: {Format.Metres(node.X)}\nY: {Format.Metres(node.Y)}\nWände: {level.WallsAt(nodeId).Count()}";
        }
        else if (_context.SelectedOpening is { } opening)
        {
            _title.Text = OpeningName(opening.Kind);
            ShowOpening(opening.Kind, opening.Width, opening.Height, opening.SillHeight, opening.Style, opening.Glazed);
            _doorButtons.Visible = opening.Kind == OpeningKind.Door;
            var sliding = opening.Style is DoorStyle.Sliding or DoorStyle.Pocket;
            _doorHinge.Text = sliding ? "Parkseite" : "Anschlag";
            _doorHinge.TooltipText = sliding ? "Tür nach der anderen Seite aufschieben" : "Band (Scharnier) auf die andere Seite";
            _doorHinge.Disabled = opening.Style == DoorStyle.Double;
            if (opening.Kind == OpeningKind.Door) _title.Text = DoorName(opening.Style);
            var hostWall = level.GetWall(opening.WallId);
            var range = OpeningPlacement.Range(level, hostWall, opening.Width);
            _info.Text = range is { } r
                ? $"Abstand zur Wand: {Format.Metres(opening.Offset - r.Min)} / {Format.Metres(r.Max - opening.Offset)}\nWanddicke: {hostWall.Thickness} mm"
                : $"Wanddicke: {hostWall.Thickness} mm";
        }
        else if (_context.SelectedZone is { } zone)
        {
            _title.Text = zone.HeightOffset >= 0 ? "Podest" : "Absenkung";
            _zoneBox.Visible = true;
            _thicknessBox.Visible = false;
            _zoneHeight.Value = zone.HeightOffset;
            _zoneEdge.Select(_zoneEdge.GetItemIndex((int)(zone.EdgeStyle == EdgeStyle.Wall ? EdgeStyle.Wall : EdgeStyle.Steps)));
            _zoneMaterial.Visible = true;
            _zoneMaterial.Select(zone.Material is { Length: > 0 } zm ? IndexOf(MaterialCatalog.Floors, zm) + 1 : 0);
            var area = Math.Abs(Polygons.SignedArea(zone.Polygon.Select(p => p.ToPointD()).ToArray()));
            var floors = _context.Floors;
            var steps = floors.SelectMany(f => f.Regions).Where(r => r.ZoneId == zone.Id && r.IsStep).Select(r => r.Height).Distinct().Count();
            var warnings = floors.SelectMany(f => f.Warnings).Where(w => w.ZoneId == zone.Id).Select(w => w.Message).Distinct();
            _info.Text = $"Fläche: {Format.SquareMetres(area)}"
                + (steps > 0 ? $"\n{steps + 1} Stufen" : "")
                + string.Concat(warnings.Select(w => $"\n⚠ {w}"));
        }
        else if (_context.SelectedRoom is { } room)
        {
            _title.Text = "Raum";
            _roomBox.Visible = true;
            _thicknessBox.Visible = false;
            _editedRoomPoint = _context.SelectedRoomPoint;
            if (!_roomName.HasFocus()) _roomName.Text = room.Info?.Name ?? "";
            _roomFloor.Select(Math.Max(0, IndexOf(MaterialCatalog.Floors, room.Info?.FloorMaterial ?? MaterialCatalog.DefaultFloor)));
            _info.Text = $"Fläche: {Format.SquareMetres(room.Area)}\nWände: {room.WallIds.Count}";
        }
        else if (_activeTool != ToolKind.Select)
        {
            ShowToolSettings();
        }
        else
        {
            var rooms = _context.Rooms;
            _title.Text = "Grundriss";
            var text = new System.Text.StringBuilder();
            text.Append($"{level.Name}: {level.Walls.Count} Wände, {rooms.Count} Räume\n");
            text.Append($"Fußboden auf {Format.Metres(level.Elevation)}\n\n");
            text.Append($"Wohnfläche {level.Name}: {Format.SquareMetres(rooms.Sum(r => r.Area))}\n");
            foreach (var r in rooms.OrderBy(r => r.DisplayName, StringComparer.CurrentCulture).ThenByDescending(r => r.Area))
                text.Append($"   {r.DisplayName}: {Format.SquareMetres(r.Area)}\n");
            if (_context.Project.Levels.Count > 1)
            {
                var summary = PlanDimensions.AreaSummary(_context.Project);
                text.Append($"\nGanzes Haus: {Format.SquareMetres(summary.Sum(s => s.Area))}\n");
                foreach (var (l, area, _) in summary.Reverse()) text.Append($"   {l.Name}: {Format.SquareMetres(area)}\n");
            }
            text.Append("(Netto-Grundfläche bis zur Wand, ohne Abzug für Dachschrägen)");
            _info.Text = text.ToString();
            _levelBox.Visible = true;
            if (!_levelName.HasFocus()) _levelName.Text = level.Name;
            _levelWallHeight.Value = level.WallHeight;
            _levelSlab.Value = level.SlabThickness;
            _levelDelete.Disabled = _context.Project.Levels.Count <= 1;
            _northAngle.Value = _context.Project.Settings.NorthAngle;
        }
        _updating = false;
    }

    /// <summary>Multiple selection: what is in it, and the group actions.</summary>
    private void ShowGroup(ElementSet group)
    {
        _title.Text = $"{group.Count} Elemente ausgewählt";
        var parts = new List<string>();
        void Part(int count, string one, string many)
        {
            if (count > 0) parts.Add($"{count} {(count == 1 ? one : many)}");
        }
        Part(group.Walls.Count, "Wand", "Wände");
        Part(group.Openings.Count, "Öffnung", "Öffnungen");
        Part(group.Zones.Count, "Podest", "Podeste");
        Part(group.Stairs.Count, "Treppe", "Treppen");
        Part(group.Roofs.Count, "Dach", "Dächer");
        Part(group.Furniture.Count, "Möbel", "Möbel");
        Part(group.Pipes.Count, "Leitung", "Leitungen");
        _info.Text = string.Join(", ", parts) + "\n\nZiehen verschiebt alle zusammen; angeschlossene Wände außerhalb der Auswahl "
            + "werden mitgezogen. Shift+Klick nimmt Elemente dazu oder heraus, Esc hebt die Auswahl auf.";
        _groupBox.Visible = true;
        _groupTargetLevel.Clear();
        foreach (var l in _context.Project.Levels.Reverse().Where(l => l.Id != _context.LevelId))
        {
            _groupTargetLevel.AddItem(l.Name);
            _groupTargetLevel.SetItemMetadata(_groupTargetLevel.ItemCount - 1, l.Id);
        }
        _groupTargetLevel.Disabled = _groupTargetLevel.ItemCount == 0;
        if (_groupTargetLevel.ItemCount == 0) _groupTargetLevel.AddItem("(nur ein Geschoss)");
    }

    private static string OpeningName(OpeningKind kind) => kind switch
    {
        OpeningKind.Door => "Tür", OpeningKind.Window => "Fenster", OpeningKind.Gate => "Garagentor", _ => "Durchgang",
    };

    private static string DoorName(DoorStyle style) => style switch
    {
        DoorStyle.Double => "Doppeltür", DoorStyle.Sliding => "Schiebetür", DoorStyle.Pocket => "Schiebetür (in der Wand)",
        DoorStyle.Swing => "Pendeltür", _ => "Tür",
    };

    private void ShowOpening(OpeningKind kind, int width, int height, int sill, DoorStyle style = DoorStyle.Single, bool glazed = false)
    {
        _doorStyleBox.Visible = kind == OpeningKind.Door;
        _doorStyle.Select(_doorStyle.GetItemIndex((int)style));
        _doorGlazed.ButtonPressed = glazed;
        _openingBox.Visible = true;
        var isWindow = kind == OpeningKind.Window;
        _openingKind.Visible = !isWindow;
        if (!isWindow) _openingKind.Select(_openingKind.GetItemIndex((int)kind));
        _openingFormatLabel.Visible = _openingFormat.Visible = kind is OpeningKind.Door or OpeningKind.Gate;
        if (_openingFormat.Visible) FillOpeningFormats(kind, width, height, style);
        _openingWidth.Value = width;
        _openingHeight.Value = height;
        _openingSillLabel.Visible = _openingSill.Visible = isWindow;
        _openingSill.Value = sill;
    }

    /// <summary>Settings of the active tool for the next element it creates.</summary>
    private void ShowToolSettings()
    {
        var c = _context;
        _info.Text = "Einstellungen für neue Elemente";
        switch (_activeTool)
        {
            case ToolKind.Wall or ToolKind.Room:
                _title.Text = _activeTool == ToolKind.Wall ? "Neue Wände" : "Neuer Raum";
                _thicknessBox.Visible = true;
                _thicknessLabel.Text = "Wanddicke";
                if (_activeTool == ToolKind.Wall)
                    FillWallAlign("Mittig auf der Linie", "Links der Linie (in Zeichenrichtung)", "Rechts der Linie (in Zeichenrichtung)", (int)c.NewWallAlign);
                else
                    FillWallAlign("Wände mittig auf dem Rechteck", "Rechteck = Außenkante", "Rechteck = Innenkante", (int)c.NewRectangleAlign);
                break;
            case ToolKind.Door:
                _title.Text = $"Neue {(c.NewDoorKind == OpeningKind.Gate ? "Garagentore" : c.NewDoorKind == OpeningKind.Passage ? "Durchgänge" : "Türen")}";
                ShowOpening(c.NewDoorKind, c.NewDoorKind == OpeningKind.Gate ? c.NewGateWidth : c.NewDoorWidth,
                    c.NewDoorKind == OpeningKind.Gate ? c.NewGateHeight : c.NewDoorHeight, 0, c.NewDoorStyle, c.NewDoorGlazed);
                break;
            case ToolKind.Window:
                _title.Text = "Neue Fenster";
                ShowOpening(OpeningKind.Window, c.NewWindowWidth, c.NewWindowHeight, c.NewWindowSill);
                break;
            case ToolKind.Zone:
                _title.Text = "Neue Bodenzonen";
                _zoneBox.Visible = true;
                _zoneHeight.Value = c.NewZoneHeight;
                _zoneEdge.Select(_zoneEdge.GetItemIndex((int)c.NewZoneEdge));
                break;
            case ToolKind.Stair:
                _title.Text = "Neue Treppen";
                _stairBox.Visible = true;
                _info.Text = $"Einstellungen für neue Treppen\nmax. Stufenhöhe {c.Project.Settings.MaxRiser} mm, Auftritt {c.Project.Settings.Tread} mm";
                break;
            case ToolKind.Roof:
                _title.Text = "Neue Dächer";
                _roofBox.Visible = true;
                _roofKind.Select(_roofKind.GetItemIndex((int)c.NewRoofKind));
                _roofPitchLabel.Visible = _roofPitch.Visible = c.NewRoofKind != RoofKind.Flat;
                _roofPitch.Value = c.NewRoofPitch;
                _roofExtras.Visible = false;
                break;
            case ToolKind.Align:
                _title.Text = "Fluchten";
                _info.Text = "Erst die Bezugswand anklicken, dann jede Wand, die auf deren Linie liegen soll. Ihre Endpunkte rücken senkrecht auf die Linie; angeschlossene Wände gehen mit.";
                break;
            case ToolKind.Measure:
                _title.Text = "Messen";
                _info.Text = "Zwei Punkte klicken. Die Messung bleibt stehen, bis du neu misst; sie verändert nichts am Plan.";
                break;
            case ToolKind.Pipe:
                _title.Text = "Neue Leitungen";
                _pipeBox.Visible = true;
                _thicknessBox.Visible = false;
                _info.Text = "Punkte klicken; den letzten Punkt nochmal klicken beendet die Leitung. Ein einzelner Punkt doppelt geklickt "
                    + "wird eine Fall-/Steigleitung. Leitungen sind nur Markierungen; die Geschosse darüber und darunter zeigen sie blass.";
                break;
            case ToolKind.Furniture:
                _title.Text = "Möbel";
                _info.Text = "";
                _libraryBox.Visible = true;
                if (_furnitureTool.Type is null) _library.DeselectAll();
                break;
        }
    }

    private void EditRoof(Func<Roof, Roof> change, string description)
    {
        if (_updating) return;
        if (_context.SelectedRoofId is null)
        {
            // No roof selected: the roof tool's settings for new roofs.
            var template = change(Roof.Create("", new Point2(0, 0), new Point2(1000, 1000), _context.NewRoofKind, _context.NewRoofPitch));
            _context.NewRoofKind = template.Kind;
            _context.NewRoofPitch = Math.Clamp(template.Pitch, Roof.MinPitch, Roof.MaxPitch);
            Refresh();
            return;
        }
        if (_context.SelectedRoofId is not { } id || _context.Level.FindRoof(id) is not { } roof) return;
        var changed = change(roof);
        if (!_context.Stack.Execute(new SetRoofCommand(_context.Project, _context.LevelId, changed, description)))
        {
            Refresh(); // invalid (e.g. pitch out of range): show the old values again
            return;
        }
        _context.NewRoofKind = changed.Kind;
        if (changed.Kind != RoofKind.Flat) _context.NewRoofPitch = changed.Pitch;
    }

    private void CommitRoomName()
    {
        if (_updating || _editedRoomPoint is not { } point) return;
        var room = RoomDetection.RoomAt(_context.Rooms, point);
        if (room is null || (room.Info?.Name ?? "") == _roomName.Text.Trim()) return;
        _context.Execute(new SetRoomNameCommand(_context.Project, _context.LevelId, point, _roomName.Text));
    }

    private SpinBox OpeningSpin(string label, int min, int max, Action<int> commit)
    {
        _openingBox.AddChild(new Label { Text = label });
        var spin = new SpinBox { MinValue = min, MaxValue = max, Step = 5, Suffix = "mm" };
        spin.ValueChanged += v => { if (!_updating) commit((int)Math.Round(v)); };
        _openingBox.AddChild(spin);
        return spin;
    }

    private void SetOpening(OpeningKind? kind = null, int? width = null, int? height = null, int? sill = null, bool? flip = null,
        bool? hingeAtB = null, DoorStyle? style = null, bool? glazed = null)
    {
        if (_updating) return;
        if (_context.SelectedOpeningId is not { } id)
        {
            _context.NewDoorStyle = style ?? _context.NewDoorStyle;
            _context.NewDoorGlazed = glazed ?? _context.NewDoorGlazed;
            SetNewOpening(_activeTool == ToolKind.Window ? OpeningKind.Window : kind ?? _context.NewDoorKind, width, height, sill);
            Refresh();
            return;
        }
        var ok = _context.Stack.Execute(new SetOpeningCommand(_context.Project, _context.LevelId, id, kind, width, height, sill, flip, hingeAtB, style, glazed));
        if (!ok)
        {
            Refresh(); // e.g. too wide for the wall: show the old values again
            return;
        }
        // The last edited door/window is the template for the next one.
        if (_context.SelectedOpening is { } o)
        {
            SetNewOpening(o.Kind, o.Width, o.Height, o.SillHeight);
            if (o.Kind == OpeningKind.Door) (_context.NewDoorStyle, _context.NewDoorGlazed) = (o.Style, o.Glazed);
        }
    }

    private void SetNewOpening(OpeningKind kind, int? width, int? height, int? sill)
    {
        var c = _context;
        switch (kind)
        {
            case OpeningKind.Window:
                c.NewWindowWidth = width ?? c.NewWindowWidth;
                c.NewWindowHeight = height ?? c.NewWindowHeight;
                c.NewWindowSill = sill ?? c.NewWindowSill;
                break;
            case OpeningKind.Gate:
                c.NewDoorKind = kind;
                c.NewGateWidth = width ?? c.NewGateWidth;
                c.NewGateHeight = height ?? c.NewGateHeight;
                break;
            default:
                c.NewDoorKind = kind;
                c.NewDoorWidth = width ?? c.NewDoorWidth;
                c.NewDoorHeight = height ?? c.NewDoorHeight;
                break;
        }
    }

    private void OnZoneEdgeSelected(long index)
    {
        if (_updating) return;
        var style = (EdgeStyle)_zoneEdge.GetItemId((int)index);
        if (_context.SelectedZoneId is not { } id)
        {
            _context.NewZoneEdge = style;
            return;
        }
        _context.Execute(new SetFloorZoneCommand(_context.Project, _context.LevelId, id, edgeStyle: style));
    }

    private void OnThicknessChanged(double value)
    {
        if (_updating) return;
        var thickness = (int)Math.Round(value);
        if (_context.SelectedWallId is { } wallId)
            _context.Execute(new SetWallThicknessCommand(_context.Project, _context.LevelId, [wallId], thickness));
        else
            _context.WallThickness = thickness;
    }
}
