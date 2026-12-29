using Godot;

namespace TrainYourAI.Game;

/// <summary>A bar that moves softly to its new value.</summary>
public partial class UiBar : Control
{
    private float _shown;
    private float _value;
    private float _flow;
    private bool _hasValue;
    private bool _isTimer;
    private bool _showFlow;

    public UiBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public Color FillColor { get; set; }

    public Color TrackColor { get; set; }

    /// <summary>For something that starts again and again: it goes back at once, so it never looks as if it still ran.</summary>
    public bool IsTimer
    {
        get => _isTimer;
        set
        {
            _isTimer = value;
            if (value)
            {
                SetProcess(true);
            }
        }
    }

    /// <summary>Draws subtle animated arrows moving toward 100 % while the bar is filling.</summary>
    public bool ShowFlow
    {
        get => _showFlow;
        set
        {
            _showFlow = value;
            if (value)
            {
                SetProcess(true);
            }
        }
    }

    private bool IsFlowing => (_showFlow || _isTimer) && _shown > 0.002f && _shown < 0.999f;

    /// <summary>0 to 1.</summary>
    public double Value
    {
        get => _value;
        set
        {
            float next = Mathf.Clamp((float)value, 0, 1);
            if (!_hasValue)
            {
                _hasValue = true;
                _value = next;
                _shown = next;
                QueueRedraw();
                if (IsFlowing)
                {
                    SetProcess(true);
                }

                return;
            }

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
        float seconds = (float)delta;
        _shown = Mathf.Lerp(_shown, _value, 1 - Mathf.Exp(-12 * seconds));
        bool settled = Mathf.Abs(_shown - _value) < 0.001f;
        if (settled)
        {
            _shown = _value;
        }

        if (IsFlowing)
        {
            float spacing = MathF.Max(14f, Size.Y * 1.8f);
            _flow = (_flow + seconds * spacing * 1.4f) % spacing;
        }
        else if (settled)
        {
            SetProcess(false);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        Ui.DrawCapsule(this, new Rect2(Vector2.Zero, Size), TrackColor);
        if (_shown > 0.002f)
        {
            float fillWidth = Mathf.Max(Size.Y, Size.X * _shown);
            Ui.DrawCapsule(this, new Rect2(0, 0, fillWidth, Size.Y), FillColor);
            if (IsFlowing)
            {
                DrawFlowArrows(fillWidth);
            }
        }
    }

    private void DrawFlowArrows(float fillWidth)
    {
        float height = Size.Y;
        float pad = MathF.Max(1.5f, height * 0.22f);
        float halfHeight = height * 0.5f - pad;
        if (halfHeight <= 0.5f)
        {
            return;
        }

        float tip = halfHeight * 0.95f;
        float centerY = height * 0.5f;
        float spacing = MathF.Max(14f, height * 1.8f);
        float lineWidth = MathF.Max(1.2f, height * 0.16f);
        float fadeMargin = MathF.Max(4f, height * 0.6f);
        float leftEdge = height * 0.2f;
        float rightEdge = fillWidth - height * 0.45f;

        for (float x = _flow; x < fillWidth; x += spacing)
        {
            float leftFade = Mathf.Clamp((x - tip - leftEdge) / fadeMargin, 0, 1);
            float rightFade = Mathf.Clamp((rightEdge - x) / fadeMargin, 0, 1);
            float fade = MathF.Min(leftFade, rightFade);
            if (fade <= 0.02f)
            {
                continue;
            }

            Vector2[] chevron =
            [
                new(x - tip, centerY - halfHeight),
                new(x, centerY),
                new(x - tip, centerY + halfHeight),
            ];
            DrawPolyline(chevron, new Color(1, 1, 1, 0.30f * fade), lineWidth, true);
        }
    }
}
