using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.App.Persistence;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Export;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Meshing;
using Hausplaner.Core.Model;

namespace Hausplaner.App.View3D;

/// <summary>
/// 3D view (Tab): sun with shadows, sky, ambient occlusion, orbit camera
/// (right mouse orbits, middle pans, wheel zooms, Pos1 shows everything).
/// Levels are rebuilt from the core's <see cref="MeshData"/> only when they changed.
/// </summary>
public partial class HouseView3D : SubViewportContainer
{
    private const float OrbitSpeed = 0.006f;

    private EditorContext _context = null!;
    private SubViewport _viewport = null!;
    private Camera3D _camera = null!;
    private Node3D _house = null!;
    private readonly Dictionary<string, Node3D> _levelNodes = new();
    private readonly HashSet<string> _dirtyLevels = new();
    private bool _allDirty = true;
    private bool _framePending = true;
    private bool _cutAway;

    /// <summary>"Dach ab": hides the levels above the active one and the active level's ceiling.</summary>
    public bool CutAway
    {
        get => _cutAway;
        set
        {
            _cutAway = value;
            ApplyVisibility();
        }
    }

    private Vector3 _target;
    private float _yaw = Mathf.DegToRad(-30);
    private float _pitch = Mathf.DegToRad(40);
    private float _distance = 20;

    private FurnitureLibrary _library = null!;

    public void Init(EditorContext context, FurnitureLibrary library)
    {
        _context = context;
        _library = library;
        context.Stack.Changed += OnModelChanged;
        context.ProjectReplaced += () =>
        {
            _framePending = true;
            ApplyDaylight();
        };
        context.LevelChanged += ApplyVisibility;
    }

    public override void _Ready()
    {
        Stretch = true;
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;

        _viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled };
        AddChild(_viewport);

        _sky = new ProceduralSkyMaterial();
        var sky = new Sky { SkyMaterial = _sky };
        var environment = _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.8f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            SsaoEnabled = true,
            SsaoRadius = 0.6f,
            SsaoIntensity = 1.5f,
        };
        _viewport.AddChild(new WorldEnvironment { Environment = environment });

        _sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-55, 35, 0),
            LightEnergy = 1.1f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 80,
        };
        _viewport.AddChild(_sun);
        ApplyDaylight();

        _house = new Node3D { Name = "Haus" };
        _viewport.AddChild(_house);

        _camera = new Camera3D { Current = true, Fov = 55, Near = 0.05f, Far = 500 };
        _viewport.AddChild(_camera);
        UpdateCamera();

        VisibilityChanged += () => { if (IsVisibleInTree()) Refresh(); };
    }

    private void OnModelChanged(ModelChange change)
    {
        InvalidateWalk();
        if (change.LevelId is { } id)
        {
            _dirtyLevels.Add(id);
            // Stairs of this level cut the floor of the level above.
            if (_context.Project.Levels.FirstOrDefault(l => l.Id == id) is { } level && _context.Project.LevelAbove(level) is { } above)
                _dirtyLevels.Add(above.Id);
        }
        else
        {
            _allDirty = true;
            ApplyDaylight(); // the north angle may have changed
        }
        if (IsVisibleInTree()) Refresh();
    }

    /// <summary>Rebuilds levels that changed since the last refresh.</summary>
    public void Refresh()
    {
        var levels = _context.Project.Levels;
        if (_allDirty)
        {
            foreach (var node in _levelNodes.Values) node.QueueFree();
            _levelNodes.Clear();
            foreach (var level in levels) _dirtyLevels.Add(level.Id);
            _allDirty = false;
        }
        foreach (var level in levels.Where(l => _dirtyLevels.Contains(l.Id)))
        {
            if (_levelNodes.Remove(level.Id, out var old)) old.QueueFree();
            var node = new Node3D { Name = level.Name.ValidateNodeName() };
            var current = level.Id == _context.LevelId; // reuse the editor's caches
            var settings = _context.Project.Settings;
            var meshes = current
                ? LevelMesher.Build(level, settings, _context.Outlines, _context.Rooms, _context.Floors)
                : LevelMesher.Build(level, settings, floorHoles: StairLayout.FloorHoles(_context.Project, level));
            foreach (var mesh in meshes) node.AddChild(MeshConverter.ToInstance(mesh));
            if (_context.Project.LevelAbove(level) is not null)
            {
                var slab = MeshConverter.ToInstance(current
                    ? SlabMesher.Build(level, settings, _context.Outlines, _context.Rooms)
                    : SlabMesher.Build(level, settings));
                slab.Name = SlabNode;
                node.AddChild(slab);
            }
            var roofs = current ? _context.Roofs : RoofLayout.ComputeAll(level);
            if (roofs.Count > 0)
            {
                var roofNode = new Node3D { Name = RoofNode };
                foreach (var roof in roofs)
                    foreach (var mesh in RoofMesher.Build(level, roof)) roofNode.AddChild(MeshConverter.ToInstance(mesh));
                node.AddChild(roofNode);
            }
            if (level.Furniture.Count > 0)
            {
                var floors = current
                    ? _context.Floors
                    : FloorLayout.ComputeAll(RoomDetection.Detect(level), level, settings, StairLayout.FloorHoles(_context.Project, level));
                node.AddChild(BuildFurniture(level, floors));
            }
            if (level == _context.Project.GroundLevel)
            {
                // Terrain with the house cut out, so sunken floors are not covered by the ground.
                var ground = MeshConverter.ToInstance(current
                    ? GroundMesher.Build(level, _context.Outlines, _context.Rooms)
                    : GroundMesher.Build(level));
                ground.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                node.AddChild(ground);
            }
            _house.AddChild(node);
            _levelNodes[level.Id] = node;
        }
        _dirtyLevels.Clear();
        ApplyVisibility();

        if (_framePending)
        {
            FrameAll();
            _framePending = false;
        }
    }

    /// <summary>
    /// Furniture of a level: built-in pieces as meshes from the core; imported models from the furniture library,
    /// or a box as placeholder if the file is missing. Each stands on the floor (or zone) at its centre.
    /// </summary>
    private Node3D BuildFurniture(Level level, IReadOnlyList<RoomFloor> floors)
    {
        var root = new Node3D { Name = FurnitureNode };
        foreach (var f in level.Furniture)
        {
            var floorMm = FurnitureLayout.FloorHeightAt(floors, f.Position.ToPointD());
            if (!f.IsImported)
            {
                foreach (var mesh in FurnitureMesher.Build(level, f, floorMm)) root.AddChild(MeshConverter.ToInstance(mesh));
                continue;
            }
            var piece = new Node3D
            {
                Name = $"{level.Name}_{f.DisplayName}_{f.Id}".ValidateNodeName(),
                Position = new Vector3(f.Position.X / 1000f, (level.Elevation + floorMm) / 1000f, -f.Position.Y / 1000f),
                // Model front (+Z) is our front (−Y in plan, +Z in 3D since z = −planY); rotation is CCW seen from above.
                Rotation = new Vector3(0, Mathf.DegToRad(f.Rotation), 0),
            };
            piece.AddChild(_library.Instantiate(f) ?? Placeholder(f));
            root.AddChild(piece);
        }
        return root;
    }

    private static MeshInstance3D Placeholder(Furniture f) => new()
    {
        Name = "Platzhalter",
        Mesh = new BoxMesh { Size = new Vector3(f.Width / 1000f, f.Height / 1000f, f.Depth / 1000f), Material = Materials.Get("furniture_missing") },
        Position = new Vector3(0, f.Height / 2000f, 0),
    };

    private const string FurnitureNode = "Moebel";
    private const string SlabNode = "Decke";
    private const string RoofNode = "Dach";

    private void ApplyVisibility()
    {
        if (_context is null) return;
        var active = _context.Level;
        foreach (var level in _context.Project.Levels)
        {
            if (!_levelNodes.TryGetValue(level.Id, out var node) || !IsInstanceValid(node)) continue;
            var cut = _cutAway && !Walking; // walking shows the whole house
            node.Visible = !cut || level.Elevation <= active.Elevation;
            if (node.GetNodeOrNull<Node3D>(SlabNode) is { } slab) slab.Visible = !cut || level.Id != active.Id;
            if (node.GetNodeOrNull<Node3D>(RoofNode) is { } roof) roof.Visible = !cut || level.Id != active.Id;
        }
    }

    /// <summary>Points the camera at the whole house (Pos1).</summary>
    public void FrameAll()
    {
        StopWalk();
        var nodes = _context.Project.Levels.SelectMany(l => l.Nodes).ToList();
        if (nodes.Count == 0)
        {
            _target = new Vector3(6, 0, -4);
            _distance = 20;
        }
        else
        {
            var min = new PointD(nodes.Min(n => n.X), nodes.Min(n => n.Y));
            var max = new PointD(nodes.Max(n => n.X), nodes.Max(n => n.Y));
            var height = _context.Project.Levels.Max(l => l.Elevation + l.WallHeight) / 1000f;
            _target = new Vector3((float)(min.X + max.X) / 2000f, height * 0.3f, -(float)(min.Y + max.Y) / 2000f);
            var diagonal = (float)PointD.Distance(min, max) / 1000f;
            _distance = Mathf.Max(diagonal * 1.1f, 6);
        }
        _yaw = Mathf.DegToRad(-30);
        _pitch = Mathf.DegToRad(45);
        UpdateCamera();
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true } button when !HasFocus():
                GrabFocus();
                HandleButton(button);
                break;
            case InputEventMouseButton button:
                HandleButton(button);
                break;
            case InputEventMouseMotion motion when motion.ButtonMask.HasFlag(MouseButtonMask.Right):
                _yaw -= motion.Relative.X * OrbitSpeed;
                _pitch = Mathf.Clamp(_pitch + motion.Relative.Y * OrbitSpeed, Mathf.DegToRad(3), Mathf.DegToRad(89));
                UpdateCamera();
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when motion.ButtonMask.HasFlag(MouseButtonMask.Middle):
                var scale = _distance * 0.0016f;
                var basis = _camera.GlobalTransform.Basis;
                _target += (-basis.X * motion.Relative.X + basis.Y * motion.Relative.Y) * scale;
                UpdateCamera();
                AcceptEvent();
                break;
        }
    }

    private void HandleButton(InputEventMouseButton button)
    {
        if (!button.Pressed) return;
        if (button.ButtonIndex == MouseButton.WheelUp) _distance = Mathf.Max(_distance * 0.9f, 0.5f);
        else if (button.ButtonIndex == MouseButton.WheelDown) _distance = Mathf.Min(_distance / 0.9f, 300);
        else return;
        UpdateCamera();
        AcceptEvent();
    }

    // ---- Export (M7, docs/06-rendering.md) ----

    /// <summary>Saves all levels (ignoring „Dach ab“) and the terrain as glTF binary.</summary>
    public Error ExportGltf(string path)
    {
        Refresh();
        var hidden = _house.FindChildren("*", owned: false).OfType<Node3D>().Where(n => !n.Visible).ToList();
        foreach (var node in hidden) node.Visible = true;
        try
        {
            var document = new GltfDocument();
            var state = new GltfState();
            var error = document.AppendFromScene(_house, state);
            return error != Error.Ok ? error : document.WriteToFilesystem(state, path);
        }
        finally
        {
            ApplyVisibility();
        }
    }

    /// <summary>Size of an export picture with the view's aspect ratio and the given width.</summary>
    public Vector2I ExportSize(int width)
    {
        var aspect = Size.X > 0 && Size.Y > 0 ? Size.Y / Size.X : 9f / 16f;
        return new Vector2I(width, Math.Max(1, (int)Math.Round(width * aspect)));
    }

    public RenderCamera CameraInfo(Vector2I size, DepthImage? depth = null)
    {
        static double[] V(Vector3 v) => [v.X, v.Y, v.Z];
        return new RenderCamera(V(_camera.GlobalPosition), V(_target), _camera.Fov, size.X, size.Y, depth?.Near, depth?.Far);
    }

    /// <summary>Renders the current camera view off screen at the given size (same picture as on screen, sharper).</summary>
    public async Task<Image> RenderImage(Vector2I size)
    {
        var (viewport, _) = MakeOffscreen(size, depth: false);
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return viewport.GetTexture().GetImage();
        }
        finally
        {
            viewport.QueueFree();
        }
    }

    /// <summary>
    /// Renders the distance from the camera (metres) per pixel: a full-screen quad reads the depth buffer and writes
    /// the linear distance into a float framebuffer. Sky pixels get the far plane distance.
    /// </summary>
    public async Task<float[]> RenderDistances(Vector2I size)
    {
        var (viewport, _) = MakeOffscreen(size, depth: true);
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = viewport.GetTexture().GetImage();
            if (image.GetFormat() != Image.Format.Rgbaf) image.Convert(Image.Format.Rgbaf);
            var rgba = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(image.GetData());
            var distances = new float[size.X * size.Y];
            for (var i = 0; i < distances.Length; i++) distances[i] = rgba[i * 4];
            return distances;
        }
        finally
        {
            viewport.QueueFree();
        }
    }

    public float FarPlane => _camera.Far;

    /// <summary>Distance from the camera to the farthest corner of the house's bounding box (metres), or null if empty.</summary>
    public double? HouseFarDistance()
    {
        var nodes = _context.Project.Levels.SelectMany(l => l.Nodes).ToList();
        if (nodes.Count == 0) return null;
        var levels = _context.Project.Levels;
        float x0 = nodes.Min(n => n.X) / 1000f, x1 = nodes.Max(n => n.X) / 1000f;
        float z0 = -nodes.Max(n => n.Y) / 1000f, z1 = -nodes.Min(n => n.Y) / 1000f;
        float y0 = levels.Min(l => l.Elevation) / 1000f - 1, y1 = levels.Max(l => l.Elevation + l.WallHeight) / 1000f;
        var eye = _camera.GlobalPosition;
        var far = 0f;
        foreach (var x in new[] { x0, x1 })
            foreach (var y in new[] { y0, y1 })
                foreach (var z in new[] { z0, z1 })
                    far = Math.Max(far, eye.DistanceTo(new Vector3(x, y, z)));
        return far + 1;
    }

    private (SubViewport, Camera3D) MakeOffscreen(Vector2I size, bool depth)
    {
        Refresh();
        var viewport = new SubViewport
        {
            Size = size,
            World3D = _viewport.World3D,
            Msaa3D = depth ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa4X,
            UseHdr2D = depth, // keeps the float distances linear and unclamped
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        var camera = new Camera3D { Fov = _camera.Fov, Near = _camera.Near, Far = _camera.Far, Current = true };
        viewport.AddChild(camera);
        if (depth)
        {
            camera.Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Colors.Black,
                TonemapMode = Godot.Environment.ToneMapper.Linear,
                AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
            };
            var quad = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(2, 2), Material = DepthMaterial },
                ExtraCullMargin = 16384,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            camera.AddChild(quad);
        }
        // Not a direct child of this container: Stretch would resize it to the view.
        _viewport.AddChild(viewport);
        camera.GlobalTransform = _camera.GlobalTransform;
        return (viewport, camera);
    }

    private static ShaderMaterial? _depthMaterial;

    private static ShaderMaterial DepthMaterial => _depthMaterial ??= new ShaderMaterial
    {
        Shader = new Shader
        {
            Code = """
                shader_type spatial;
                render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled;
                uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
                void vertex() {
                    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
                }
                void fragment() {
                    float depth = textureLod(depth_texture, SCREEN_UV, 0.0).r;
                    vec4 view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
                    ALBEDO = vec3(length(view.xyz / view.w));
                }
                """,
        },
    };

    private void UpdateCamera()
    {
        if (_camera is null || Walking) return;
        var offset = new Vector3(
            Mathf.Cos(_pitch) * Mathf.Sin(_yaw),
            Mathf.Sin(_pitch),
            Mathf.Cos(_pitch) * Mathf.Cos(_yaw)) * _distance;
        _camera.Position = _target + offset;
        _camera.LookAt(_target, Vector3.Up);
    }
}
