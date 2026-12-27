using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Short messages at the upper right. They come in from the side and leave by themselves.</summary>
public partial class Toasts : VBoxContainer
{
    private const double ShowSeconds = 4.5;
    private const double FadeSeconds = 0.35;
    private const int MostToasts = 5;

    private readonly List<(PanelContainer Panel, double[] Age)> _toasts = [];

    public string LastText { get; private set; } = "";

    public void Show(string title, string? text = null, Color? color = null)
    {
        LastText = title;
        StyleBoxFlat box = UiStyle.CreateBox(new Color(UiStyle.Background, 0.9f), 14, 18, 11);
        box.BorderWidthLeft = 4;
        box.BorderColor = color ?? UiStyle.Accent;
        PanelContainer panel = HudParts.CreatePanel(box, new Vector2(300, 0));
        panel.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 0);
        panel.AddChild(column);
        column.AddChild(HudParts.CreateText(title, 19, 600));
        if (!string.IsNullOrEmpty(text))
        {
            column.AddChild(HudParts.CreateText(text, 16, 400, UiStyle.SoftText));
        }

        panel.Modulate = Colors.Transparent;
        AddChild(panel);
        _toasts.Add((panel, [0]));
        while (_toasts.Count > MostToasts)
        {
            RemoveFirst();
        }
    }

    public override void _Process(double delta)
    {
        foreach ((PanelContainer panel, double[] age) in _toasts)
        {
            age[0] += delta;
            double share = Math.Min(age[0], ShowSeconds - age[0]) / FadeSeconds;
            panel.Modulate = new Color(1, 1, 1, (float)Math.Clamp(share, 0, 1));
        }

        while (_toasts.Count > 0 && _toasts[0].Age[0] >= ShowSeconds)
        {
            RemoveFirst();
        }
    }

    private void RemoveFirst()
    {
        _toasts[0].Panel.QueueFree();
        _toasts.RemoveAt(0);
    }
}
