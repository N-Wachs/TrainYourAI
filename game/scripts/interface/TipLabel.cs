using Godot;

namespace TrainYourAI.Game;

/// <summary>A text with a dotted line below it, there is an explanation for it.</summary>
public partial class TipLabel : Label
{
    public override void _Draw()
    {
        const float dot = 1.8f;
        const float step = 4;
        Font font = GetThemeFont("font");
        int size = GetThemeFontSize("font_size");
        float baseline = (Size.Y - font.GetHeight(size)) / 2 + font.GetAscent(size);
        float width = Mathf.Min(Size.X, font.GetStringSize(Text, HorizontalAlignment.Left, -1, size).X);
        for (float x = 0; x < width; x += step)
        {
            DrawRect(new Rect2(x, Mathf.Round(baseline + 4), dot, dot), GetThemeColor("font_color"));
        }
    }
}
