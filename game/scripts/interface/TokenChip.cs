using Godot;

namespace TrainYourAI.Game;

/// <summary>A token on its own colour, the same everywhere. Very long ones are cut off.</summary>
public partial class TokenChip : Control
{
    private readonly string _text;
    private readonly Color _color;
    private readonly int _textSize;

    public TokenChip(string token, int textSize = 17, float maxWidth = float.MaxValue)
    {
        _textSize = textSize;
        _color = UiStyle.GetTokenColor(token);
        _text = Shorten(token, textSize, maxWidth);
        Size = new Vector2(GetWidth(_text, textSize), GetHeight(textSize));
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public TokenChip() : this("")
    {
    }

    public override void _Draw() => DrawChip(this, Vector2.Zero, _text, _color, _textSize);

    public static float GetHeight(int textSize) => Mathf.Round(textSize * 1.4f) + 6;

    public static float GetWidth(string token, int textSize) =>
        Mathf.Ceil(UiStyle.CodeFont.GetStringSize(token, HorizontalAlignment.Left, -1, textSize).X) + 20;

    /// <summary>All letters of the font have the same width, so the number of letters that fit is known.</summary>
    public static string Shorten(string token, int textSize, float maxWidth)
    {
        if (GetWidth(token, textSize) <= maxWidth)
        {
            return token;
        }

        int letters = (int)((maxWidth - 20) / UiStyle.CodeFont.GetStringSize("m", HorizontalAlignment.Left, -1, textSize).X) - 1;
        return token[..Math.Clamp(letters, 1, token.Length)] + "\u2026";
    }

    /// <summary>Draws a chip on another element, for lists with very many tokens.</summary>
    /// <param name="color">The colour of the whole token, the text can be shortened.</param>
    public static void DrawChip(CanvasItem canvas, Vector2 position, string text, Color color, int textSize)
    {
        var box = new Rect2(position, GetWidth(text, textSize), GetHeight(textSize));
        canvas.DrawStyleBox(UiStyle.GetBox(color, 8), box);
        Font font = UiStyle.CodeFont;
        float baseline = (box.Size.Y - font.GetHeight(textSize)) / 2 + font.GetAscent(textSize);
        canvas.DrawString(font, position + new Vector2(10, baseline), text, HorizontalAlignment.Left, -1, textSize, UiStyle.TokenText);
    }
}
