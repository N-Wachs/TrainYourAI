using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Online;

/// <summary>Names above the other players with a small grey picture of what they do, and the own colour at the lower left.</summary>
public partial class PlayerTags : Control
{
    private const string MonitorIcon = "<rect x='3' y='4' width='18' height='12' rx='2'/><path d='M8 20h8M12 16v4'/>";
    private const string ScrewdriverIcon = "<path d='M14.5 9.5 20 4M11 10l3 3-6.5 6.5a2.1 2.1 0 0 1-3-3z'/>";
    private const string PauseIcon = "<path d='M8 5v14M16 5v14' stroke-width='4'/>";

    private static readonly Color IconColor = new("aab2bd");

    private readonly Dictionary<int, (VBoxContainer Tag, PanelContainer Icon, Activity[] Shown)> _tags = [];
    private PanelContainer? _own;

    /// <summary>The own name at the edge would only disturb at the monitor and while working.</summary>
    public bool IsOwnVisible
    {
        set
        {
            if (_own != null)
            {
                _own.Visible = value;
            }
        }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowOwn(OnlinePlayer? player)
    {
        if (player == null || _own != null)
        {
            return;
        }

        StyleBoxFlat box = UiStyle.CreateBox(new Color(UiStyle.Background, 0.66f), 12, 16, 7);
        box.ContentMarginLeft = 12;
        _own = HudParts.CreatePanel(box);
        HBoxContainer row = HudParts.WithSeparation(new HBoxContainer(), 10);
        row.AddChild(OnlineParts.CreateSwatch(player.Color));
        row.AddChild(HudParts.CreateText(player.Name, 17, 600));
        _own.AddChild(row);
        _own.SetAnchorsPreset(LayoutPreset.BottomLeft);
        _own.GrowVertical = GrowDirection.Begin;
        (_own.OffsetLeft, _own.OffsetTop, _own.OffsetBottom) = (24, -24, -24);
        AddChild(_own);
    }

    /// <param name="camera">Null while nothing of the room can be seen.</param>
    public void Show(IReadOnlyCollection<Bean> beans, Camera3D? camera)
    {
        foreach (int number in _tags.Keys.Where(number => beans.All(bean => bean.Player.Number != number)).ToArray())
        {
            _tags[number].Tag.QueueFree();
            _tags.Remove(number);
        }

        foreach (Bean bean in beans)
        {
            if (!_tags.TryGetValue(bean.Player.Number, out (VBoxContainer Tag, PanelContainer Icon, Activity[] Shown) tag))
            {
                _tags[bean.Player.Number] = tag = Create(bean.Player.Name);
            }

            bool isVisible = camera != null && bean.Visible && bean.Presence != null && !camera.IsPositionBehind(bean.Top);
            tag.Tag.Visible = isVisible;
            if (!isVisible)
            {
                continue;
            }

            ShowIcon(tag.Icon, tag.Shown, bean.Presence!.Activity);
            tag.Tag.ResetSize();
            Vector2 size = tag.Tag.Size;
            tag.Tag.Position = (camera!.UnprojectPosition(bean.Top) - new Vector2(size.X / 2, size.Y)).Round();
        }
    }

    private (VBoxContainer, PanelContainer, Activity[]) Create(string name)
    {
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 6);
        PanelContainer icon = HudParts.CreatePanel(UiStyle.CreateBox(new Color(UiStyle.Background, 0.6f), 8, 5, 5));
        icon.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        icon.Visible = false;
        column.AddChild(icon);
        PanelContainer plate = HudParts.CreatePanel(UiStyle.CreateBox(new Color(UiStyle.Background, 0.72f), 9, 12, 2));
        plate.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        plate.AddChild(HudParts.CreateText(name, 17, 600));
        column.AddChild(plate);
        AddChild(column);
        return (column, icon, [Activity.Walking]);
    }

    private static void ShowIcon(PanelContainer panel, Activity[] shown, Activity activity)
    {
        if (shown[0] == activity)
        {
            return;
        }

        shown[0] = activity;
        HudParts.Clear(panel);
        panel.Visible = activity != Activity.Walking;
        if (panel.Visible)
        {
            panel.AddChild(OnlineParts.CreateIcon(activity switch
            {
                Activity.AtMonitor => MonitorIcon,
                Activity.AtMachine => ScrewdriverIcon,
                _ => PauseIcon,
            }, 20, IconColor));
        }
    }
}
