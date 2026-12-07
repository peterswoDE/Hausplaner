using System.Globalization;
using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Wall tool (W): click-click-click draws a chain; double click, right click or Esc ends it;
/// clicking the chain's start point closes it. While drawing, typing a length in metres + Enter sets it exactly.
/// </summary>
public sealed class WallTool(FloorPlanView view, EditorContext context) : ITool
{
    private Point2? _start;
    private Point2? _chainFirst;
    private SnapResult? _hover;
    private string _lengthInput = "";

    public string Hint => _start is null
        ? "Wand: Startpunkt klicken · Alt = feiner Fang"
        : _lengthInput.Length > 0
            ? "Wand: Länge in Metern eingeben, Enter setzt sie · Rücktaste korrigiert · Esc verwirft die Eingabe"
            : "Wand: nächsten Punkt klicken oder Länge in m tippen · Doppelklick, Rechtsklick oder Esc beendet · Klick auf Startpunkt schließt";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = view.Snap(motion.Position, _start);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                if (click.DoubleClick)
                {
                    EndChain();
                    return true;
                }
                var p = view.Snap(click.Position, _start).Point;
                if (_start is null) _start = _chainFirst = p;
                else AddWallTo(p);
                _lengthInput = "";
                _hover = view.Snap(click.Position, _start);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                EndChain();
                return true;

            default:
                return false;
        }
    }

    public bool HandleKey(InputEventKey key)
    {
        if (_start is null || key.CtrlPressed) return false;
        var c = (char)key.Unicode;
        if (char.IsAsciiDigit(c) || ((c == ',' || c == '.') && !_lengthInput.Contains(',')))
        {
            _lengthInput += c == '.' ? ',' : c;
            return true;
        }
        if (key.Keycode == Key.Backspace && _lengthInput.Length > 0)
        {
            _lengthInput = _lengthInput[..^1];
            return true;
        }
        if (key.Keycode is Key.Enter or Key.KpEnter && _lengthInput.Length > 0)
        {
            if (double.TryParse(_lengthInput, NumberStyles.Float, Format.German, out var metres) && metres > 0)
            {
                var start = _start.Value;
                var target = _hover?.Point ?? start + new Point2(1000, 0);
                var dir = (target - start).ToPointD().Normalized();
                if (target == start) dir = new PointD(1, 0);
                AddWallTo(Point2.Round(start.ToPointD() + dir * (metres * 1000)));
            }
            _lengthInput = "";
            return true;
        }
        return false;
    }

    private void AddWallTo(Point2 p)
    {
        if (_start is not { } start || p == start) return;
        context.Execute(new AddWallCommand(context.Project, context.LevelId, start, p, context.WallThickness, context.NewWallLoadBearing,
            context.NewWallAlign));
        if (p == _chainFirst) EndChain();
        else _start = p;
    }

    public void Draw()
    {
        if (_hover is not { } hover) return;
        if (_start is { } start && start != hover.Point)
        {
            var a = start.ToPointD();
            var b = hover.Point.ToPointD();
            if (_lengthInput.Length > 0 && double.TryParse(_lengthInput, NumberStyles.Float, Format.German, out var m) && m > 0)
                b = a + (b - a).Normalized() * (m * 1000);
            var rect = FloorPlanView.WallRectangle(a, b, context.WallThickness, context.NewWallAlign);
            view.FillPolygon(rect, FloorPlanView.Accent with { A = 0.35f });
            view.OutlinePolygon(rect, FloorPlanView.Accent, 1.5f);
            var text = _lengthInput.Length > 0 ? $"{_lengthInput} m ⏎" : Format.Metres(PointD.Distance(a, b));
            view.DrawLabel(view.ToScreen((a + b) * 0.5) + new Vector2(0, -22), text,
                _lengthInput.Length > 0 ? FloorPlanView.Accent : FloorPlanView.WallFill);
        }
        if (_chainFirst is { } first && _start is not null)
            view.DrawArc(view.ToScreen(first), 5, 0, Mathf.Tau, 16, FloorPlanView.Accent, 1.5f, true);
        view.DrawSnapMarker(hover);
    }

    public bool Cancel()
    {
        if (_lengthInput.Length > 0)
        {
            _lengthInput = "";
            return true;
        }
        if (_start is null) return false;
        EndChain();
        return true;
    }

    public void Deactivate()
    {
        EndChain();
        _hover = null;
    }

    private void EndChain()
    {
        _start = null;
        _chainFirst = null;
        _lengthInput = "";
    }
}
