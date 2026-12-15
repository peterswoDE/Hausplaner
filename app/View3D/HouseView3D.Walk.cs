using Godot;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.View3D;

/// <summary>
/// „Begehen“ (G): first-person view at eye height. The mouse looks around (captured), W/A/S/D or the arrow keys walk,
/// Shift runs. Walls stop the walker, doors let it through, steps, podiums and stairs are climbed
/// (<see cref="WalkSpace"/>). Esc or G returns to the orbit camera.
/// </summary>
public partial class HouseView3D
{
    private const float LookSpeed = 0.0025f;
    private const double WalkSpeed = 1400; // mm/s
    private const double RunSpeed = 3200;
    private const float WalkFov = 70;
    private const float OrbitFov = 55;

    private WalkSpace? _walkSpace;
    private PointD _walkPosition;
    private double _walkHeight;
    private float _walkEye;
    private float _walkYaw;
    private float _walkPitch;

    public bool Walking { get; private set; }

    /// <summary>Raised when walking starts or stops (status bar, level bar button).</summary>
    public event Action<bool>? WalkingChanged;

    public void ToggleWalk()
    {
        if (Walking) StopWalk();
        else StartWalk();
    }

    public void StartWalk()
    {
        if (Walking || _context is null) return;
        Refresh();
        _walkSpace = WalkSpace.Build(_context.Project);
        // Start below the orbit target on the active level (or in its largest room), looking the same way.
        var preferred = _context.SelectedRoomPoint ?? new PointD(_target.X * 1000, -_target.Z * 1000);
        (_walkPosition, _walkHeight) = _walkSpace.Start(_context.Level, preferred);
        _walkEye = EyeY(_walkHeight);
        _walkYaw = _yaw;
        _walkPitch = 0;
        Walking = true;
        _camera.Fov = WalkFov;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        GrabFocus();
        ApplyVisibility();
        UpdateWalkCamera();
        WalkingChanged?.Invoke(true);
    }

    public void StopWalk()
    {
        if (!Walking) return;
        Walking = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _camera.Fov = OrbitFov;
        // Keep looking at the place where the walk ended.
        _target = new Vector3((float)_walkPosition.X / 1000f, (float)(_walkHeight + 1000) / 1000f, -(float)_walkPosition.Y / 1000f);
        _distance = Mathf.Min(_distance, 12);
        _yaw = _walkYaw;
        ApplyVisibility();
        UpdateCamera();
        WalkingChanged?.Invoke(false);
    }

    private static float EyeY(double floorMm) => (float)(floorMm + WalkSpace.EyeHeight) / 1000f;

    public override void _Input(InputEvent @event)
    {
        if (!Walking) return;
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _walkYaw -= motion.Relative.X * LookSpeed;
                _walkPitch = Mathf.Clamp(_walkPitch - motion.Relative.Y * LookSpeed, Mathf.DegToRad(-80), Mathf.DegToRad(80));
                UpdateWalkCamera();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.G }:
                StopWalk();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Keycode: Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right or Key.Shift } key
                when !key.CtrlPressed:
                GetViewport().SetInputAsHandled(); // movement keys are polled in _Process, not tool shortcuts
                break;
            case InputEventMouseButton:
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!Walking) return;
        if (!IsVisibleInTree())
        {
            StopWalk();
            return;
        }
        var forward = Axis(Key.W, Key.Up) - Axis(Key.S, Key.Down);
        var right = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
        if (forward != 0 || right != 0)
        {
            _walkSpace ??= WalkSpace.Build(_context.Project);
            // Plan directions: forward = (−sin yaw, cos yaw), right = (cos yaw, sin yaw) (3D z = −plan y).
            var (sin, cos) = Math.SinCos(_walkYaw);
            var dir = new PointD(-sin * forward + cos * right, cos * forward + sin * right).Normalized();
            var speed = Input.IsKeyPressed(Key.Shift) ? RunSpeed : WalkSpeed;
            (_walkPosition, _walkHeight) = _walkSpace.Move(_walkPosition, _walkHeight, dir * (speed * delta));
        }
        // Steps and stairs: the eye follows the floor smoothly instead of jumping.
        var eye = EyeY(_walkHeight);
        _walkEye = Mathf.Abs(eye - _walkEye) < 0.002f ? eye : Mathf.Lerp(_walkEye, eye, (float)Math.Min(1, delta * 12));
        UpdateWalkCamera();
    }

    private static int Axis(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1 : 0;

    private void UpdateWalkCamera()
    {
        _camera.Position = new Vector3((float)_walkPosition.X / 1000f, _walkEye, -(float)_walkPosition.Y / 1000f);
        _camera.Rotation = new Vector3(_walkPitch, _walkYaw, 0);
    }

    /// <summary>The model changed while walking (undo in 3D): rebuild the walkable space on the next step.</summary>
    private void InvalidateWalk() => _walkSpace = null;
}
