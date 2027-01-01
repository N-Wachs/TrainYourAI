using Godot;

namespace TrainYourAI.Game.Online;

/// <summary>The cursor of another player on the PC.</summary>
/// <param name="Page">Name of the page.</param>
/// <param name="Selection">What is chosen there.</param>
public sealed record OtherCursor(int Number, string Name, Color Color, string Page, string Selection, Vector2 Position);

/// <summary>An arrow in the colour of a player, with the name below it.</summary>
public partial class PlayerCursor : Control
{
    private static readonly Vector2[] Arrow = [new(2, 2), new(2, 25), new(8, 19.5f), new(12, 29), new(16.5f, 27), new(12.5f, 18), new(21, 18)];
    private const float FadedOpacity = 0.38f;

    private readonly Color _color;
    private readonly string _name;
    private Vector2 _wanted;
    private bool _wasPlaced;

    public PlayerCursor(Color color, string name)
    {
        _color = color;
        _name = name;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public PlayerCursor() : this(Colors.White, "")
    {
    }

    /// <summary>For the real cursor of this player, 25 x 32 at a window with a height of 900.</summary>
    public static ImageTexture CreateTexture(Color color, float scale)
    {
        var image = new Image();
        image.LoadSvgFromString("<svg xmlns='http://www.w3.org/2000/svg' width='25' height='32' viewBox='0 0 25 32'><path d='M2 2v23l6-5.5 4 9.5 4.5-2-4-9h8.5z' "
            + $"fill='#{color.ToHtml(false)}' stroke='#fff' stroke-width='2.2' stroke-linejoin='round'/></svg>", Mathf.Clamp(scale, 0.6f, 4));
        return ImageTexture.CreateFromImage(image);
    }

    /// <param name="isSame">False if the other player sees something different at this place.</param>
    public void Show(Vector2 position, bool isSame)
    {
        _wanted = position;
        Modulate = new Color(1, 1, 1, isSame ? 1 : FadedOpacity);
        if (!_wasPlaced)
        {
            _wasPlaced = true;
            Position = position;
        }
    }

    public override void _Process(double delta) => Position = Position.Lerp(_wanted, 1 - Mathf.Exp(-18 * (float)delta));

    public override void _Draw()
    {
        DrawArrow(this, Vector2.Zero, 1, _color);
        if (_name.Length == 0)
        {
            return;
        }

        Font font = UiStyle.GetFont(700);
        float width = font.GetStringSize(_name, HorizontalAlignment.Left, -1, 14).X;
        DrawStyleBox(UiStyle.GetBox(_color, 7), new Rect2(21, 25, width + 16, 21));
        DrawString(font, new Vector2(29, 40), _name, HorizontalAlignment.Left, -1, 14, new Color("10131a"));
    }

    public static void DrawArrow(CanvasItem item, Vector2 place, float scale, Color color)
    {
        Vector2[] points = [.. Arrow.Select(point => place + point * scale)];
        item.DrawColoredPolygon(points, color);
        item.DrawPolyline([.. points, points[0], points[1]], Colors.White, 2.2f * scale, true);
    }
}

/// <summary>Small arrows at a page in the dock for all other players who have it open.</summary>
public partial class DockArrows : Control
{
    private const float Scale13 = 13 / 25f;

    private Color[] _colors = [];

    public void Show(Color[] colors)
    {
        if (!colors.SequenceEqual(_colors))
        {
            _colors = colors;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        for (int index = 0; index < _colors.Length; index++)
        {
            PlayerCursor.DrawArrow(this, new Vector2(index * 11, 0), Scale13, _colors[index]);
        }
    }
}
