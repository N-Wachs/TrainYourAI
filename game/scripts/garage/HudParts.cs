using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Small building blocks of the display: panels, texts, key tiles and rows of hints.</summary>
public static class HudParts
{
    public static readonly Color Good = new("5fd08a");
    public static readonly Color Warning = new("f2b84b");
    public static readonly Color Bad = new("f07167");

    /// <summary>Lies over the garage while a window is open.</summary>
    public static readonly Color Shade = new(0.02f, 0.025f, 0.035f, 0.7f);

    public static PanelContainer CreatePanel(StyleBox box, Vector2 smallestSize = default)
    {
        var panel = new PanelContainer { CustomMinimumSize = smallestSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", box);
        return panel;
    }

    /// <summary>The dark, slightly transparent panel of everything that lies over the garage.</summary>
    public static PanelContainer CreateGlass(int radius = 16, int sides = 16, int ends = 12, float opacity = 0.88f) =>
        CreatePanel(UiStyle.CreateBox(new Color(UiStyle.Background, opacity), radius, sides, ends));

    public static CenterContainer CreateCenter()
    {
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return center;
    }

    /// <summary>A window in the middle of the picture with its title. Everything else belongs into the column.</summary>
    public static CenterContainer CreateWindow(string title, float width, out VBoxContainer column)
    {
        CenterContainer center = CreateCenter();
        StyleBoxFlat box = UiStyle.CreateBox(UiStyle.Face, 24, 32, 28);
        box.ShadowColor = new Color(0, 0, 0, 0.4f);
        box.ShadowSize = 30;
        PanelContainer panel = CreatePanel(box, new Vector2(width, 0));
        center.AddChild(panel);
        column = WithSeparation(new VBoxContainer(), 12);
        panel.AddChild(column);
        column.AddChild(CreateText(title, 32, 600));
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        return center;
    }

    public static Label CreateText(string text, int size = 20, int weight = 400, Color? color = null)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", UiStyle.CreateFont(weight));
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? UiStyle.Text);
        return label;
    }

    public static T WithSeparation<T>(T container, int pixels) where T : BoxContainer
    {
        container.AddThemeConstantOverride("separation", pixels);
        container.MouseFilter = Control.MouseFilterEnum.Ignore;
        return container;
    }

    public static Button CreateButton(string text, Action pressed, bool isMain = false)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, 54),
            FocusMode = Control.FocusModeEnum.None,
        };
        if (isMain)
        {
            button.ThemeTypeVariation = "MainButton";
        }

        button.Pressed += pressed;
        return button;
    }

    /// <summary>The key as a small light tile, beside it what it does.</summary>
    public static HBoxContainer CreateKeyHint(string key, string text, int size = 20)
    {
        HBoxContainer row = WithSeparation(new HBoxContainer(), 12);
        PanelContainer tile = CreatePanel(UiStyle.CreateBox(UiStyle.Text, 8, 10, 0), new Vector2(size * 1.7f, size * 1.7f));
        tile.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        Label keyText = CreateText(key, size, 700, UiStyle.Background);
        keyText.HorizontalAlignment = HorizontalAlignment.Center;
        keyText.VerticalAlignment = VerticalAlignment.Center;
        tile.AddChild(keyText);
        row.AddChild(tile);
        row.AddChild(CreateText(text, size));
        return row;
    }

    public static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
