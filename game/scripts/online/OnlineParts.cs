using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Online;

/// <summary>Building blocks of the online windows. Colours and sizes are those of ui_drafts/update_1_5.</summary>
public static class OnlineParts
{
    public const string LockIcon = "<rect x='5' y='11' width='14' height='9' rx='2'/><path d='M8 11V8a4 4 0 0 1 8 0v3'/>";
    public const string RefreshIcon = "<path d='M20 11a8 8 0 1 0-.7 4.5M20 4v7h-7'/>";

    public static readonly Color Faint = new("6d7684");

    private static readonly Dictionary<string, Texture2D> Icons = [];

    public static Color GetColor(PlayerColor color) => color switch
    {
        PlayerColor.Blue => new Color("3f8cff"),
        PlayerColor.Green => new Color("3fcf7f"),
        PlayerColor.Yellow => new Color("ffd13b"),
        _ => new Color("b36bff"),
    };

    public static Label CreateWrappedText(string text, int size = 18, Color? color = null)
    {
        Label label = HudParts.CreateText(text, size, 400, color ?? UiStyle.SoftText);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    /// <summary>One line that ends with dots if it is too long.</summary>
    public static Label CreateCell(string text, float width, int size = 18, int weight = 400, Color? color = null)
    {
        Label label = HudParts.CreateText(text, size, weight, color ?? UiStyle.SoftText);
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.ClipText = true;
        label.CustomMinimumSize = new Vector2(width, 0);
        label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return label;
    }

    public static Button CreateSmallButton(string text, Action pressed)
    {
        Button button = HudParts.CreateButton(text, pressed);
        button.CustomMinimumSize = new Vector2(0, 40);
        button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        button.AddThemeFontSizeOverride("font_size", 17);
        SetBoxes(button, UiStyle.CreateBox(UiStyle.Raised, 9, 16, 4), UiStyle.CreateBox(UiStyle.RaisedHover, 9, 16, 4));
        button.AddThemeStyleboxOverride("disabled", UiStyle.CreateBox(new Color(UiStyle.Raised, 0.4f), 9, 16, 4));
        button.AddThemeColorOverride("font_disabled_color", new Color(UiStyle.Text, 0.4f));
        return button;
    }

    public static Button CreateIconButton(string icon, string tip, Action pressed)
    {
        Button button = HudParts.CreateButton("", pressed);
        button.CustomMinimumSize = new Vector2(54, 54);
        button.TooltipText = tip;
        button.AddChild(CreateIcon(icon, 24, UiStyle.Text, new Vector2(15, 15)));
        return button;
    }

    public static TextureRect CreateIcon(string icon, float size, Color color, Vector2 position = default) => new()
    {
        // First of all, otherwise the picture decides the size.
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        Texture = GetIcon(icon),
        Modulate = color,
        Position = position,
        Size = new Vector2(size, size),
        CustomMinimumSize = new Vector2(size, size),
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>A title above an input field. Enter does the same as the main button of the window.</summary>
    public static LineEdit AddField(Container parent, string? title, string text, int longest, Action? submitted = null, bool isSecret = false)
    {
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 8);
        parent.AddChild(column);
        if (title != null)
        {
            column.AddChild(HudParts.CreateText(title, 17, 400, UiStyle.SoftText));
        }

        LineEdit field = CreateField(text, longest);
        field.Secret = isSecret;
        field.SecretCharacter = "•";
        field.TextSubmitted += _ => submitted?.Invoke();
        column.AddChild(field);
        return field;
    }

    public static LineEdit CreateField(string text, int longest)
    {
        var field = new LineEdit
        {
            Text = text,
            MaxLength = longest,
            CustomMinimumSize = new Vector2(0, 54),
            ContextMenuEnabled = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        field.AddThemeStyleboxOverride("normal", CreateFieldBox(UiStyle.Line));
        field.AddThemeStyleboxOverride("focus", CreateFieldBox(UiStyle.Accent));
        field.AddThemeColorOverride("font_color", UiStyle.Text);
        field.AddThemeColorOverride("font_placeholder_color", Faint);
        field.AddThemeColorOverride("caret_color", UiStyle.Text);
        field.AddThemeColorOverride("selection_color", new Color(UiStyle.Accent, 0.4f));
        field.AddThemeFontSizeOverride("font_size", 20);
        return field;
    }

    public static Panel CreateSwatch(PlayerColor color)
    {
        var swatch = new Panel
        {
            CustomMinimumSize = new Vector2(14, 14),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        swatch.AddThemeStyleboxOverride("panel", UiStyle.CreateBox(GetColor(color), 7));
        return swatch;
    }

    public static void SetBoxes(Button button, StyleBox normal, StyleBox hover)
    {
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("pressed", normal);
        button.AddThemeStyleboxOverride("hover", hover);
    }

    private static StyleBoxFlat CreateFieldBox(Color border)
    {
        StyleBoxFlat box = UiStyle.CreateBox(UiStyle.Field, 10, 18, 8);
        box.SetBorderWidthAll(1);
        box.BorderColor = border;
        return box;
    }

    private static Texture2D GetIcon(string icon)
    {
        if (!Icons.TryGetValue(icon, out Texture2D? texture))
        {
            var image = new Image();
            image.LoadSvgFromString("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' width='24' height='24' fill='none' stroke='#fff' "
                + $"stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>{icon}</svg>", 3);
            Icons[icon] = texture = ImageTexture.CreateFromImage(image);
        }

        return texture;
    }
}

/// <summary>A turning ring while something takes longer.</summary>
public partial class Spinner : Control
{
    private const float Radius = 15;
    private const float TurnsPerSecond = 1.1f;

    private float _angle;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(34, 50);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        _angle = Mathf.PosMod(_angle + (float)delta * TurnsPerSecond * Mathf.Tau, Mathf.Tau);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var center = new Vector2(17, 27);
        DrawArc(center, Radius, 0, Mathf.Tau, 48, UiStyle.Raised, 4, true);
        DrawArc(center, Radius, _angle, _angle + Mathf.Pi / 2, 16, UiStyle.Accent, 4, true);
    }
}
