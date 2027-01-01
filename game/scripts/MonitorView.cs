using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// Moves the camera between the player and a monitor. The player stays in the 3D garage the whole time:
/// at the end of the way only the monitor and its edge are visible, and the mouse works on the 3D screen.
/// </summary>
public partial class MonitorView : CanvasLayer
{
    private const double MoveSeconds = 0.6;
    private const float BaseAspect = 16f / 9;

    private Camera3D _camera = null!;
    private readonly ColorRect[] _bars = new ColorRect[2];
    private ComputerStation? _station;
    private Camera3D? _playerCamera;
    private double _progress;
    private bool _isLeaving;

    /// <summary>The player has the control again.</summary>
    public event Action? Left;

    public Camera3D Camera => _camera;

    public bool IsActive => _station != null;

    /// <summary>The camera has arrived and the interface can be used.</summary>
    public bool IsSeated { get; private set; }

    public override void _Ready()
    {
        _camera = new Camera3D
        {
            Near = 0.03f,
            PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off,
        };
        AddChild(_camera);

        // Only needed if the window is not 16:9: they cover what would be visible beside the monitor.
        for (int index = 0; index < _bars.Length; index++)
        {
            _bars[index] = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            AddChild(_bars[index]);
        }
    }

    public void Enter(ComputerStation station, Camera3D playerCamera)
    {
        if (IsActive)
        {
            return;
        }

        _station = station;
        _playerCamera = playerCamera;
        _progress = 0;
        _isLeaving = false;
        _camera.Fov = playerCamera.Fov;
        _camera.GlobalTransform = playerCamera.GlobalTransform;
        _camera.MakeCurrent();
    }

    public void Leave()
    {
        if (!IsActive || _isLeaving)
        {
            return;
        }

        if (IsSeated)
        {
            IsSeated = false;
            _station!.SetInUse(false);
            MouseCapture.Set(true);
        }

        _isLeaving = true;
    }

    /// <summary>Without the way back, for example because everything moves into another garage.</summary>
    public void LeaveAtOnce()
    {
        if (IsActive)
        {
            Leave();
            Finish();
        }
    }

    /// <summary>Where a point of the interface is on the window, in the coordinates of the root viewport.</summary>
    public Vector2 GetWindowPosition(Vector2 interfacePosition)
    {
        return _camera.UnprojectPosition(_station!.GetWorldPosition(interfacePosition));
    }

    public override void _Input(InputEvent inputEvent)
    {
        // Standing up is handled by GarageGame.
        if (!IsSeated || inputEvent.IsAction(InputActions.Back))
        {
            return;
        }

        if (inputEvent is InputEventMouse mouseEvent)
        {
            PushMouse(mouseEvent);
            GetViewport().SetInputAsHandled();
        }
        else if (inputEvent is InputEventKey)
        {
            _station!.PushInput(inputEvent);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (_station == null)
        {
            return;
        }

        if (!IsSeated)
        {
            _progress = Mathf.Clamp(_progress + (_isLeaving ? -delta : delta) / MoveSeconds, 0, 1);
        }

        PlaceCamera();
        PlaceBars();

        if (_isLeaving && _progress <= 0)
        {
            Finish();
        }
        else if (!_isLeaving && !IsSeated && _progress >= 1)
        {
            IsSeated = true;
            _station.SetInUse(true);
            MouseCapture.Set(false);
        }
    }

    private void Finish()
    {
        _playerCamera!.MakeCurrent();
        _station = null;
        foreach (ColorRect bar in _bars)
        {
            bar.Visible = false;
        }

        Left?.Invoke();
    }

    private void PushMouse(InputEventMouse mouseEvent)
    {
        Vector2? position = FindInterfacePosition(mouseEvent.Position);
        if (position == null)
        {
            return;
        }

        var converted = (InputEventMouse)mouseEvent.Duplicate();
        converted.Position = position.Value;
        converted.GlobalPosition = position.Value;
        if (converted is InputEventMouseMotion motion)
        {
            Vector2? previous = FindInterfacePosition(mouseEvent.Position - motion.Relative);
            motion.Relative = position.Value - (previous ?? position.Value);
        }

        _station!.PushInput(converted);
    }

    private Vector2? FindInterfacePosition(Vector2 windowPosition)
    {
        return _station!.FindInterfacePosition(
            _camera.ProjectRayOrigin(windowPosition),
            _camera.ProjectRayNormal(windowPosition));
    }

    private void PlaceCamera()
    {
        Vector2 windowSize = GetViewport().GetVisibleRect().Size;
        Transform3D start = _playerCamera!.GlobalTransform;
        Transform3D end = _station!.GetViewingPosition(_camera.Fov, windowSize.X / windowSize.Y);
        float eased = Mathf.SmoothStep(0f, 1f, (float)_progress);
        _camera.GlobalTransform = start.InterpolateWith(end, eased);
    }

    /// <summary>Slides the bars in from the sides (or from above and below) at the end of the way.</summary>
    private void PlaceBars()
    {
        Vector2 windowSize = GetViewport().GetVisibleRect().Size;
        bool isWide = windowSize.X / windowSize.Y > BaseAspect;
        float fullSize = isWide
            ? (windowSize.X - windowSize.Y * BaseAspect) / 2
            : (windowSize.Y - windowSize.X / BaseAspect) / 2;
        float size = fullSize * Mathf.SmoothStep(0.5f, 1f, (float)_progress);
        foreach (ColorRect bar in _bars)
        {
            bar.Visible = size > 0.5f;
            bar.Size = isWide ? new Vector2(size, windowSize.Y) : new Vector2(windowSize.X, size);
        }

        _bars[1].Position = windowSize - _bars[1].Size;
    }
}
