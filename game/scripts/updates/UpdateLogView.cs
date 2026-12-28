using System.Globalization;
using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game.Updates;

/// <summary>The versions with their features, one below the other. Scrolls if there are many.</summary>
public partial class UpdateLogView : ScrollContainer
{
    public const float WindowWidth = 760;

    private const float LargestHeight = 540;
    private const int ScrollBarSpace = 20;

    private readonly IReadOnlyList<UpdateEntry> _entries;
    private VBoxContainer _column = null!;

    public UpdateLogView(IReadOnlyList<UpdateEntry> entries)
    {
        _entries = entries;
    }

    public UpdateLogView() : this([])
    {
    }

    public static string ToText(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        HorizontalScrollMode = ScrollMode.Disabled;
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_right", ScrollBarSpace);
        AddChild(margin);
        _column = HudParts.WithSeparation(new VBoxContainer(), 0);
        margin.AddChild(_column);
        foreach (UpdateEntry entry in _entries)
        {
            AddEntry(entry);
        }

        _column.MinimumSizeChanged += FitHeight;
        FitHeight();
    }

    private void FitHeight() => CustomMinimumSize = new Vector2(0, Math.Min(_column.GetCombinedMinimumSize().Y, LargestHeight));

    private void AddEntry(UpdateEntry entry)
    {
        if (_column.GetChildCount() > 0)
        {
            AddSpace(24);
            _column.AddChild(new ColorRect { Color = UiStyle.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
            AddSpace(20);
        }

        HBoxContainer head = HudParts.WithSeparation(new HBoxContainer(), 24);
        Label title = HudParts.CreateText(entry.Title, 24, 600);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        head.AddChild(HudParts.CreateText($"{entry.Version}, {ToText(entry.Date)}", 17, 400, UiStyle.SoftText));
        _column.AddChild(head);
        foreach (UpdateFeature feature in entry.Features)
        {
            AddSpace(12);
            _column.AddChild(HudParts.CreateText(feature.Name, 20, 600));
            Label text = HudParts.CreateText(feature.Text, 18, 400, UiStyle.SoftText);
            text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _column.AddChild(text);
        }
    }

    private void AddSpace(float height) => _column.AddChild(new Control { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore });
}
