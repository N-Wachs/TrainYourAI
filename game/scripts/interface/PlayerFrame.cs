using Godot;

namespace TrainYourAI.Game;

/// <summary>Thin lines inside of a button, one for every other player who has chosen it.</summary>
public partial class PlayerFrame : Control
{
    private const int LineWidth = 2;

    private Color[] _colors = [];
    private int _inset;
    private int _radius;

    public bool IsEmpty => _colors.Length == 0;

    /// <param name="inset">Space for the edge that shows the own choice.</param>
    public void Show(Color[] colors, int inset, int radius)
    {
        if (inset != _inset || radius != _radius || !colors.SequenceEqual(_colors))
        {
            _colors = colors;
            _inset = inset;
            _radius = radius;
            QueueRedraw();
        }
    }

    /// <summary>The own choice has changed, the lines of the others stay.</summary>
    public void SetInset(int inset) => Show(_colors, inset, _radius);

    public override void _Draw()
    {
        for (int index = 0; index < _colors.Length; index++)
        {
            int inset = _inset + index * LineWidth;
            DrawStyleBox(UiStyle.GetBox(Colors.Transparent, Math.Max(0, _radius - inset), _colors[index], LineWidth), new Rect2(Vector2.Zero, Size).Grow(-inset));
        }
    }
}
