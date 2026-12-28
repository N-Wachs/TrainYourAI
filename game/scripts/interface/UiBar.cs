using Godot;

namespace TrainYourAI.Game;

/// <summary>A bar that moves softly to its new value.</summary>
public partial class UiBar : Control
{
    private float _shown;
    private float _value;

    public UiBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public Color FillColor { get; set; }

    public Color TrackColor { get; set; }

    /// <summary>For something that starts again and again: it goes back at once, so it never looks as if it still ran.</summary>
    public bool IsTimer { get; set; }

    /// <summary>0 to 1.</summary>
    public double Value
    {
        get => _value;
        set
        {
            float next = Mathf.Clamp((float)value, 0, 1);
            if (next != _value)
            {
                if (IsTimer && next < _value)
                {
                    _shown = next;
                    QueueRedraw();
                }

                _value = next;
                SetProcess(true);
            }
        }
    }

    public void SetColor(Color color)
    {
        if (color != FillColor)
        {
            FillColor = color;
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        _shown = Mathf.Lerp(_shown, _value, 1 - Mathf.Exp(-12 * (float)delta));
        if (Mathf.Abs(_shown - _value) < 0.001f)
        {
            _shown = _value;
            SetProcess(false);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        Ui.DrawCapsule(this, new Rect2(Vector2.Zero, Size), TrackColor);
        if (_shown > 0.002f)
        {
            Ui.DrawCapsule(this, new Rect2(0, 0, Mathf.Max(Size.Y, Size.X * _shown), Size.Y), FillColor);
        }
    }
}
