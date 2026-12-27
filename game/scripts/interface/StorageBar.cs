using Godot;

namespace TrainYourAI.Game;

/// <summary>A bar with one coloured part for every model.</summary>
public partial class StorageBar : Control
{
    private readonly IReadOnlyList<(double Share, Color Color)> _parts;

    public StorageBar(IReadOnlyList<(double Share, Color Color)> parts)
    {
        _parts = parts;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        DrawStyleBox(UiStyle.GetBox(UiStyle.Raised, 9), new Rect2(Vector2.Zero, Size));
        float x = 0;
        foreach ((double share, Color color) in _parts)
        {
            float width = Math.Min(Size.X - x, Size.X * (float)share);
            if (width >= 1)
            {
                DrawStyleBox(UiStyle.GetBox(color, 5), new Rect2(x, 0, Math.Max(3, width - 3), Size.Y));
            }

            x += width;
        }
    }
}
