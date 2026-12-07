using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Export;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Meshing;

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

    public void Init(EditorContext context)
    {
        _context = context;
        context.Stack.Changed += OnModelChanged;
        context.ProjectReplaced += () => _framePending = true;
        context.LevelChanged += ApplyVisibility;
    }

    public override void _Ready()
    {
        Stretch = true;
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;

        _viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled };
        AddChild(_viewport);

        var sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() };
        var environment = new Godot.Environment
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

        _viewport.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-55, 35, 0),
            LightEnergy = 1.1f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 80,
        });

        _house = new Node3D { Name = "Haus" };
        _viewport.AddChild(_house);

        _camera = new Camera3D { Current = true, Fov = 55, Near = 0.05f, Far = 500 };
        _viewport.AddChild(_camera);
        UpdateCamera();

        VisibilityChanged += () => { if (IsVisibleInTree()) Refresh(); };
    }

    private void OnModelChanged(ModelChange change)
    {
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
            if (level == levels.MinBy(l => l.Elevation))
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

    private const string SlabNode = "Decke";
    private const string RoofNode = "Dach";

    private void ApplyVisibility()
    {
        if (_context is null) return;
        var active = _context.Level;
        foreach (var level in _context.Project.Levels)
        {
            if (!_levelNodes.TryGetValue(level.Id, out var node) || !IsInstanceValid(node)) continue;
            node.Visible = !_cutAway || level.Elevation <= active.Elevation;
            if (node.GetNodeOrNull<Node3D>(SlabNode) is { } slab) slab.Visible = !_cutAway || level.Id != active.Id;
            if (node.GetNodeOrNull<Node3D>(RoofNode) is { } roof) roof.Visible = !_cutAway || level.Id != active.Id;
        }
    }

    /// <summary>Points the camera at the whole house (Pos1).</summary>
    public void FrameAll()
    {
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
        if (_camera is null) return;
        var offset = new Vector3(
            Mathf.Cos(_pitch) * Mathf.Sin(_yaw),
            Mathf.Sin(_pitch),
            Mathf.Cos(_pitch) * Mathf.Cos(_yaw)) * _distance;
        _camera.Position = _target + offset;
        _camera.LookAt(_target, Vector3.Up);
    }
}
