using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>The text on the small dark display of a case or a rack: what the machine does. It shrinks until it fits.</summary>
public partial class JobDisplay : Label3D
{
    private const int LetterPixels = 48;

    private readonly Vector2 _size;
    private readonly float _letterHeight;

    /// <param name="size">Of the display, in metres.</param>
    /// <param name="letterHeight">Of a line that has enough space, in metres.</param>
    public JobDisplay(Vector2 size, float letterHeight)
    {
        _size = size;
        _letterHeight = letterHeight;
        Text = "";
        Font = UiStyle.CreateFont(700);
        FontSize = LetterPixels;
        LineSpacing = -10;
        OutlineSize = 0;
        PixelSize = letterHeight / LetterPixels;
        Modulate = new Color("8fd6ff");
        DoubleSided = false;
    }

    public JobDisplay() : this(new Vector2(0.07f, 0.02f), 0.0095f)
    {
    }

    public void ShowText(string text)
    {
        if (Text == text)
        {
            return;
        }

        Text = text;
        string[] lines = text.Split('\n');
        float width = lines.Max(line => Font.GetStringSize(line, HorizontalAlignment.Left, -1, LetterPixels).X);
        float height = lines.Length * (Font.GetHeight(LetterPixels) + LineSpacing);
        PixelSize = Mathf.Min(_letterHeight / LetterPixels, Mathf.Min(_size.X / Mathf.Max(width, 1), _size.Y / height));
    }
}
