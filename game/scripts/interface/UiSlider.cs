using Godot;

namespace TrainYourAI.Game;

/// <summary>A slider with a large round knob.</summary>
public partial class UiSlider : Control
{
    private double _value;
    private bool _isHovered;
    private bool _isLocked;

    public UiSlider()
    {
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => SetHovered(true);
        MouseExited += () => SetHovered(false);
    }

    public event Action<double>? Moved;

    public event Action? Released;

    public float KnobSize { get; init; } = 34;

    public float TrackHeight { get; init; } = 12;

    public Color FillColor { get; init; } = Colors.Transparent;

    /// <summary>Only shows its value and cannot be moved.</summary>
    public bool IsLocked
    {
        get => _isLocked;
        set
        {
            if (_isLocked != value)
            {
                _isLocked = value;
                QueueRedraw();
            }
        }
    }

    public bool IsDragged { get; private set; }

    /// <summary>0 to 1.</summary>
    public double Value
    {
        get => _value;
        set
        {
            double next = Math.Clamp(value, 0, 1);
            if (Math.Abs(next - _value) > 1e-6)
            {
                _value = next;
                QueueRedraw();
            }
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (IsLocked)
        {
            return;
        }

        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            IsDragged = button.Pressed;
            if (button.Pressed)
            {
                MoveTo(button.Position.X);
            }
            else
            {
                Released?.Invoke();
            }

            QueueRedraw();
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion motion && IsDragged)
        {
            MoveTo(motion.Position.X);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        float middle = Size.Y / 2;
        float knobX = IsLocked ? Size.X * (float)_value : KnobSize / 2 + (Size.X - KnobSize) * (float)_value;
        Ui.DrawCapsule(this, new Rect2(0, middle - TrackHeight / 2, Size.X, TrackHeight), UiStyle.Raised);
        if (FillColor.A > 0 && knobX > 0)
        {
            Ui.DrawCapsule(this, new Rect2(0, middle - TrackHeight / 2, knobX, TrackHeight), FillColor);
        }

        if (IsLocked)
        {
            return;
        }

        float size = KnobSize * (IsDragged ? 1.08f : 1);
        Color normal = FillColor.A > 0 ? FillColor : UiStyle.Accent;
        Color color = _isHovered || IsDragged ? normal.Lightened(0.15f) : normal;
        DrawCircle(new Vector2(knobX, middle), size / 2, color, true, -1, true);
    }

    private void MoveTo(float x)
    {
        Value = (x - KnobSize / 2) / (Size.X - KnobSize);
        Moved?.Invoke(_value);
    }

    private void SetHovered(bool isHovered)
    {
        _isHovered = isHovered;
        QueueRedraw();
    }
}
