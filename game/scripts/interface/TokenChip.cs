using Godot;

namespace TrainYourAI.Game;

/// <summary>A known token. The first click marks it red, the second one deletes it.</summary>
public partial class TokenChip : UiButton
{
    private const int TextSize = 18;

    public TokenChip(string token, bool isMarked, Action action) : base("", action, ButtonLook.Normal, TextSize)
    {
        string text = isMarked ? token + " x" : token;
        float width = UiStyle.CodeFont.GetStringSize(text, HorizontalAlignment.Left, -1, TextSize).X + 22;
        Size = new Vector2(Math.Max(34, width), 34);
        Color color = isMarked ? UiStyle.Bad : UiStyle.GetTokenColor(token);
        Ui.AddPanel(this, 0, 0, Size.X, Size.Y, color, 8);
        Label label = Ui.AddText(this, text, 0, 4, Size.X, TextSize, UiStyle.TokenText, 600, HorizontalAlignment.Center);
        label.AddThemeFontOverride("font", UiStyle.CodeFont);
        MouseEntered += () => SelfModulate = Modulate = new Color(1.12f, 1.12f, 1.12f);
        MouseExited += () => SelfModulate = Modulate = Colors.White;
    }
}
