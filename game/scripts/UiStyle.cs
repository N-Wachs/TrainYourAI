using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// The modern look of all interface elements: colours, font, buttons. The colours are those of the dark style
/// in ui_drafts/pc_interface/style.css.
/// </summary>
public static class UiStyle
{
    public static readonly Color Background = new("101318");
    public static readonly Color Face = new("1a1e25");
    public static readonly Color FaceHover = new("20252d");
    public static readonly Color Raised = new("262c36");
    public static readonly Color RaisedHover = new("383e48");
    public static readonly Color Field = new("14171d");
    public static readonly Color Line = new("2d333e");
    public static readonly Color Text = new("f2f4f7");
    public static readonly Color SoftText = new("9da7b5");
    public static readonly Color Accent = new("7ea2ff");
    public static readonly Color AccentHover = new("93b1fe");
    public static readonly Color AccentText = new("0d1220");
    public static readonly Color Good = new("6fd596");
    public static readonly Color Bad = new("ff8d7c");
    public static readonly Color Gold = new("f5c451");
    public static readonly Color Teal = new("58c3b5");
    public static readonly Color Violet = new("b794ff");
    public static readonly Color Orange = new("f4a261");
    public static readonly Color GoldHover = new("f8d27a");
    public static readonly Color GoldText = new("2b1f00");
    public static readonly Color TokenText = new("17181a");

    public const int PanelRadius = 16;

    private const int ButtonRadius = 10;

    private static readonly Color[] TokenColors =
        [new("f0b9a0"), new("a9d3c5"), new("e8d38c"), new("b9c4ea"), new("dcb3d4"), new("bcd79a")];

    private static readonly Dictionary<int, Font> TextFonts = [];
    private static readonly Dictionary<(Color, int, Color, int), StyleBoxFlat> Boxes = [];

    private static Font? _displayFont;
    private static Font? _codeFont;

    /// <summary>For large numbers and headlines.</summary>
    public static Font DisplayFont => _displayFont ??= new SystemFont
    {
        FontNames = ["Segoe UI Variable Display", "Segoe UI", "sans-serif"],
        FontWeight = 600,
    };

    /// <summary>For the letters and tokens of the tokenizer and for program code.</summary>
    public static Font CodeFont => _codeFont ??= new SystemFont
    {
        FontNames = ["Cascadia Mono", "Consolas", "monospace"],
        FontWeight = 600,
    };

    public static Theme CreateTheme()
    {
        var theme = new Theme { DefaultFont = CreateFont(400), DefaultFontSize = 20 };
        theme.SetColor("font_color", "Label", Text);

        theme.SetFont("font", "Button", CreateFont(600));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color" })
        {
            theme.SetColor(state, "Button", Text);
        }

        SetButtonBoxes(theme, "Button", Raised, RaisedHover);

        theme.AddType("MainButton");
        theme.SetTypeVariation("MainButton", "Button");
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color" })
        {
            theme.SetColor(state, "MainButton", AccentText);
        }

        SetButtonBoxes(theme, "MainButton", Accent, AccentHover);
        SetScrollBar(theme);
        return theme;
    }

    public static Font CreateFont(int weight)
    {
        return new SystemFont
        {
            FontNames = ["Segoe UI Variable Text", "Segoe UI", "sans-serif"],
            FontWeight = weight,
        };
    }

    /// <summary>The same as <see cref="CreateFont"/>, but every weight is loaded only once.</summary>
    public static Font GetFont(int weight)
    {
        if (!TextFonts.TryGetValue(weight, out Font? font))
        {
            TextFonts[weight] = font = CreateFont(weight);
        }

        return font;
    }

    /// <summary>A shared rounded surface. Never change it, use <see cref="CreateBox"/> for an own one.</summary>
    public static StyleBoxFlat GetBox(Color color, int radius, Color? border = null, int borderWidth = 0)
    {
        var key = (color, radius, border ?? Colors.Transparent, borderWidth);
        if (!Boxes.TryGetValue(key, out StyleBoxFlat? box))
        {
            Boxes[key] = box = CreateBox(color, radius);
            box.SetBorderWidthAll(borderWidth);
            box.BorderColor = key.Item3;
        }

        return box;
    }

    public static StyleBoxFlat CreateBox(Color color, int radius, int marginSides = 0, int marginEnds = 0)
    {
        var box = new StyleBoxFlat { BgColor = color, AntiAliasing = true };
        box.SetCornerRadiusAll(radius);
        box.ContentMarginLeft = marginSides;
        box.ContentMarginRight = marginSides;
        box.ContentMarginTop = marginEnds;
        box.ContentMarginBottom = marginEnds;
        return box;
    }

    /// <summary>Every token always has the same colour.</summary>
    public static Color GetTokenColor(string token)
    {
        uint hash = 7;
        foreach (char letter in token)
        {
            hash = hash * 31 + letter;
        }

        return TokenColors[hash % TokenColors.Length];
    }

    /// <summary>The colour of a kind of model, also used for its datasets.</summary>
    public static Color GetKindColor(string kind) => kind switch
    {
        "story" => new Color("d9c79a"),
        "languages" => new Color("58c3b5"),
        "homework" => new Color("f0a35e"),
        "assistant" => new Color("e07fb4"),
        "code" => new Color("8fd06a"),
        "researcher" => new Color("b394f5"),
        "medicine" => new Color("e4676b"),
        _ => Accent,
    };

    private static void SetButtonBoxes(Theme theme, string type, Color normal, Color hover)
    {
        theme.SetStylebox("normal", type, CreateBox(normal, ButtonRadius, 20, 10));
        theme.SetStylebox("hover", type, CreateBox(hover, ButtonRadius, 20, 10));
        theme.SetStylebox("pressed", type, CreateBox(normal, ButtonRadius, 20, 10));
        theme.SetStylebox("focus", type, new StyleBoxEmpty());
    }

    private static void SetScrollBar(Theme theme)
    {
        theme.SetStylebox("scroll", "VScrollBar", CreateBox(new Color(Raised, 0.5f), 5, 5, 0));
        theme.SetStylebox("scroll_focus", "VScrollBar", new StyleBoxEmpty());
        theme.SetStylebox("grabber", "VScrollBar", CreateBox(new Color("4a5260"), 5));
        theme.SetStylebox("grabber_highlight", "VScrollBar", CreateBox(new Color("5d6676"), 5));
        theme.SetStylebox("grabber_pressed", "VScrollBar", CreateBox(new Color("6b7585"), 5));
    }
}
