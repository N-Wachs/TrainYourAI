using Godot;

namespace TrainYourAI.Game;

/// <summary>Short ways to create the elements of the PC interface at a fixed place.</summary>
public static class Ui
{
    private const string TipKey = "tip";
    private static readonly StyleBoxFlat CapsuleBox = new() { AntiAliasing = true, CornerDetail = 12 };

    public static Label AddText(
        Control parent, string text, float x, float y, float width, int size = 19, Color? color = null, int weight = 400,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            Text = text,
            Position = new Vector2(x, y),
            HorizontalAlignment = align,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        SetFont(label, size, color ?? UiStyle.Text, weight);
        parent.AddChild(label);
        label.Size = new Vector2(width, GetLineHeight(size));
        return label;
    }

    /// <summary>A large number or headline.</summary>
    public static Label AddDisplay(
        Control parent, string text, float x, float y, float width, int size, Color? color = null,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Label label = AddText(parent, text, x, y, width, size, color, 600, align);
        label.AddThemeFontOverride("font", UiStyle.DisplayFont);
        return label;
    }

    /// <summary>A text with several lines, its height follows from the text.</summary>
    public static Label AddParagraph(Control parent, string text, float x, float y, float width, int size = 19, Color? color = null, int weight = 400)
    {
        Label label = AddText(parent, text, x, y, width, size, color ?? UiStyle.SoftText, weight);
        label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.Size = new Vector2(width, GetTextHeight(text, width, size, weight));
        return label;
    }

    /// <summary>A text with a dotted line that explains itself when the mouse is over it.</summary>
    public static TipLabel AddTipText(Control parent, string text, string tip, float x, float y, int size = 16, Color? color = null, int weight = 400)
    {
        var label = new TipLabel { Text = text, Position = new Vector2(x, y), MouseFilter = Control.MouseFilterEnum.Pass };
        SetFont(label, size, color ?? UiStyle.SoftText, weight);
        parent.AddChild(label);
        label.Size = new Vector2(Measure(text, size, weight) + 2, GetLineHeight(size));
        SetTip(label, tip);
        return label;
    }

    public static UiButton AddButton(
        Control parent, string text, float x, float y, float width, float height, Action action,
        ButtonLook look = ButtonLook.Normal, int size = 19, string sound = "click", int radius = 10, string? place = null)
    {
        var button = new UiButton(text, action, look, size) { Position = new Vector2(x, y), Sound = sound, Radius = radius, PlaceName = place };
        parent.AddChild(button);
        button.Size = new Vector2(width > 0 ? width : GetButtonWidth(text, size), height);
        return button;
    }

    public static float GetButtonWidth(string text, int size) => Measure(text, size, 600) + size * 1.9f;

    public static Panel AddPanel(Control parent, float x, float y, float width, float height, Color? color = null, int radius = UiStyle.PanelRadius, Color? edge = null)
    {
        var panel = new Panel { Position = new Vector2(x, y), MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiStyle.GetBox(color ?? UiStyle.Face, radius, edge, edge == null ? 0 : 1));
        parent.AddChild(panel);
        panel.Size = new Vector2(width, height);
        return panel;
    }

    /// <summary>A few words in their colour on a light shade of it.</summary>
    /// <param name="shade">How strong the surface is, 0 to 1.</param>
    public static void AddBadge(Control parent, string text, float x, float y, float width, float height, int size, Color color, float shade = 0.16f)
    {
        Panel badge = AddPanel(parent, x, y, width, height, new Color(color, shade), 8);
        AddText(badge, text, 0, 2, width, size, color, 600, HorizontalAlignment.Center);
    }

    /// <summary>A darker surface with a thin edge.</summary>
    public static Panel AddField(Control parent, float x, float y, float width, float height) =>
        AddPanel(parent, x, y, width, height, UiStyle.Field, UiStyle.PanelRadius, UiStyle.Line);

    public static UiBar AddBar(Control parent, float x, float y, float width, float height = 10, Color? color = null, Color? track = null)
    {
        var bar = new UiBar { Position = new Vector2(x, y), FillColor = color ?? UiStyle.Accent, TrackColor = track ?? UiStyle.Raised };
        parent.AddChild(bar);
        bar.Size = new Vector2(width, height);
        return bar;
    }

    public static ScrollContainer AddScroll(Control parent, float x, float y, float width, float height, Section content)
    {
        var scroll = new ScrollContainer
        {
            Position = new Vector2(x, y),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        parent.AddChild(scroll);
        scroll.Size = new Vector2(width, height);
        scroll.AddChild(content);
        return scroll;
    }

    /// <summary>A picture that fills its place, whatever size its file has.</summary>
    public static TextureRect AddPicture(Control parent, Texture2D picture, float x, float y, float width, float height)
    {
        var image = new TextureRect
        {
            Texture = picture,
            Position = new Vector2(x, y),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        parent.AddChild(image);
        image.Size = new Vector2(width, height);
        return image;
    }

    public static UiDot AddDot(Control parent, float x, float y, float size, Color color)
    {
        var dot = new UiDot(color) { Position = new Vector2(x, y), Size = new Vector2(size, size) };
        parent.AddChild(dot);
        return dot;
    }

    /// <summary>A rounded line, for bars. Uses a single StyleBoxFlat so ends are seamless without visible dots.</summary>
    public static void DrawCapsule(CanvasItem canvas, Rect2 box, Color color)
    {
        if (box.Size.X <= 0 || box.Size.Y <= 0)
        {
            return;
        }

        CapsuleBox.BgColor = color;
        CapsuleBox.SetCornerRadiusAll(Mathf.CeilToInt(box.Size.Y / 2));
        canvas.DrawStyleBox(CapsuleBox, box);
    }

    /// <summary>Puts elements next to each other and continues in the next line. Returns the used height.</summary>
    public static float Flow(IEnumerable<Control> controls, float x, float y, float width, float gapX, float gapY)
    {
        float left = x;
        float top = y;
        float rowHeight = 0;
        foreach (Control control in controls)
        {
            if (left > x && left + control.Size.X > x + width)
            {
                left = x;
                top += rowHeight + gapY;
                rowHeight = 0;
            }

            control.Position = new Vector2(left, top);
            left += control.Size.X + gapX;
            rowHeight = Math.Max(rowHeight, control.Size.Y);
        }

        return top + rowHeight - y;
    }

    public static void SetTip(Control control, string tip) => control.SetMeta(TipKey, tip);

    /// <summary>The explanation of an element or of what it lies in, null if there is none.</summary>
    public static (Control Control, string Text)? FindTip(Control? control)
    {
        for (Node? node = control; node is Control current; node = node.GetParent())
        {
            if (current.HasMeta(TipKey) && current.GetMeta(TipKey).AsString() is { Length: > 0 } tip)
            {
                return (current, tip);
            }
        }

        return null;
    }

    /// <summary>Only changes the text if it is different, this saves a new layout.</summary>
    public static void Show(Label label, string text, Color? color = null)
    {
        if (label.Text != text)
        {
            label.Text = text;
        }

        if (color is { } wanted && label.GetThemeColor("font_color") != wanted)
        {
            label.AddThemeColorOverride("font_color", wanted);
        }
    }

    public static void Show(Button button, string text)
    {
        if (button.Text != text)
        {
            button.Text = text;
        }
    }

    public static float Measure(string text, int size, int weight = 400) =>
        UiStyle.GetFont(weight).GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>The width of a text from <see cref="AddDisplay"/>.</summary>
    public static float MeasureDisplay(string text, int size) => UiStyle.DisplayFont.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    public static float GetLineHeight(int size) => Mathf.Ceil(size * 1.4f);

    /// <summary>The height of a label that breaks its text at this width.</summary>
    public static float GetTextHeight(string text, float width, int size, int weight = 400)
    {
        const TextServer.LineBreakFlag breaks = TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;
        const int lineSpace = 3;
        Font font = UiStyle.GetFont(weight);
        float height = font.GetMultilineStringSize(text, HorizontalAlignment.Left, width, size, -1, breaks).Y;
        float lineHeight = font.GetHeight(size);
        int lines = Math.Max(1, Mathf.RoundToInt(height / lineHeight));
        return lines * Mathf.Ceil(lineHeight) + (lines - 1) * lineSpace;
    }

    /// <summary>Lets something appear softly from a small distance.</summary>
    public static void Appear(Control control, float fromY = 14, double delay = 0)
    {
        float y = control.Position.Y;
        control.Modulate = new Color(1, 1, 1, 0);
        control.Position += new Vector2(0, fromY);
        Tween tween = control.CreateTween().SetParallel();
        tween.TweenProperty(control, "modulate:a", 1f, 0.2).SetDelay(delay);
        tween.TweenProperty(control, "position:y", y, 0.26).SetDelay(delay).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    public static string Percent(double share) => $"{Math.Round(share * 100):0} %";

    /// <summary>Tokens or letters per second.</summary>
    public static string Rate(double value) =>
        value.ToString(value < 100 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture);

    public static string Number(double value, string format = "0.0") => value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);

    public static string Watts(double watts) => watts.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " W";

    private static void SetFont(Label label, int size, Color color, int weight)
    {
        label.VerticalAlignment = VerticalAlignment.Center;
        label.AddThemeFontOverride("font", UiStyle.GetFont(weight));
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
    }
}
