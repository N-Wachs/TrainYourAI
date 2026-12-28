using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>What lies over the open machine: the list of its parts, the spare parts as cards and the keys.</summary>
public partial class InstallPanel : Control
{
    private static readonly Vector2 CardSize = new(178, 172);

    private readonly PartPictures _pictures = new();
    private readonly List<(PartId Part, PanelContainer Card)> _cards = [];
    private Label _title = null!;
    private Label _subtitle = null!;
    private VBoxContainer _list = null!;
    private Label _message = null!;
    private PanelContainer _messageBox = null!;
    private HBoxContainer _row = null!;
    private Label _emptyText = null!;
    private HBoxContainer _keys = null!;
    private PanelContainer _tip = null!;
    private Label _tipTitle = null!;
    private Label _tipText = null!;
    private PartId? _pressed;

    /// <summary>The mouse button went down on a card.</summary>
    public event Action<PartId>? CardPressed;

    /// <summary>The mouse moves with the button still down.</summary>
    public event Action<PartId>? CardDragged;

    public event Action<PartId>? CardReleased;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Theme = UiStyle.CreateTheme();
        AddChild(_pictures);
        BuildList();
        BuildBottom();
        BuildTip();
    }

    /// <summary>Middle of the card of a part, in the coordinates of the root viewport.</summary>
    public Vector2? FindCard(PartId part)
    {
        PanelContainer? card = _cards.FirstOrDefault(entry => entry.Part == part).Card;
        return card?.GetGlobalRect().GetCenter();
    }

    public void ShowMachine(MachineView view, Simulation.Game game)
    {
        Pc pc = view.Pc;
        _title.Text = view.Title;
        double provides = pc.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) ? game.Parts.Get(psu).Provides : 0;
        double watts = game.GetPcWatts(pc);
        _subtitle.Text = provides > 0 ? FormattableString.Invariant($"Needs {watts:N0} of {provides:N0} W") : $"No {game.Data.GetKind(PartKinds.Psu, pc.Form).Name.ToLowerInvariant()} yet";
        _subtitle.AddThemeColorOverride("font_color", provides > 0 && watts > provides ? HudParts.Bad : UiStyle.SoftText);

        HudParts.Clear(_list);
        if (pc.IsServer)
        {
            ShowModules(pc, game);
            return;
        }

        foreach (string kind in PartKinds.All)
        {
            string kindName = game.Data.GetKind(kind).Name;
            if (kind != PartKinds.Gpu)
            {
                AddListRow(kindName, pc.Parts.TryGetValue(kind, out PartId? part) ? game.Parts.Get(part).Name : null, true);
                continue;
            }

            int slots = Math.Max(1, game.CountGpuSlots(pc));
            for (int slot = 0; slot < slots; slot++)
            {
                string? name = pc.Gpus[slot] is { } gpu ? game.Parts.Get(gpu).Name : null;
                AddListRow(slots > 1 ? $"{kindName} {slot + 1}" : kindName, name, slot == 0 && pc.Gpus.All(other => other == null));
            }
        }
    }

    public void ShowCards(MachineView view, Simulation.Game game, PartId? chosen)
    {
        HudParts.Clear(_row);
        _cards.Clear();
        IReadOnlyList<string> kinds = view.Pc.IsServer ? PartKinds.OfServers : PartKinds.All;
        // Parts for the other form of machine would only be in the way.
        var groups = game.State.Inventory.Where(part => part.Form == view.Pc.Form).GroupBy(part => part)
            .OrderBy(group => game.GetInstallProblem(view.Pc, group.Key) != null)
            .ThenBy(group => kinds.ToList().IndexOf(group.Key.Kind))
            .ThenByDescending(group => group.Key.Tier);
        foreach (IGrouping<PartId, PartId> group in groups)
        {
            PanelContainer card = CreateCard(game.Parts.Get(group.Key), group.Count(), group.Key == chosen, game.GetInstallProblem(view.Pc, group.Key) == null);
            _row.AddChild(card);
            _cards.Add((group.Key, card));
        }

        _emptyText.Text = $"No spare {(view.Pc.IsServer ? "modules" : "parts")}. New ones come with the next delivery.";
        _emptyText.Visible = _cards.Count == 0;
    }

    public void ShowMessage(string? text, bool isProblem = false)
    {
        _messageBox.Visible = !string.IsNullOrEmpty(text);
        _message.Text = text ?? "";
        _message.AddThemeColorOverride("font_color", isProblem ? HudParts.Warning : UiStyle.Text);
    }

    public void ShowKeys(IEnumerable<(string Key, string Text)> keys)
    {
        HudParts.Clear(_keys);
        foreach ((string key, string text) in keys)
        {
            PanelContainer box = HudParts.CreateGlass(14, 12, 8);
            box.AddChild(HudParts.CreateKeyHint(key, text, 17));
            _keys.AddChild(box);
        }
    }

    /// <summary>Name of the part under the mouse.</summary>
    public void ShowTip(string? title, string text = "", Vector2 mouse = default)
    {
        _tip.Visible = title != null;
        if (title == null)
        {
            return;
        }

        _tipTitle.Text = title;
        _tipText.Text = text;
        _tip.ResetSize();
        Vector2 position = mouse + new Vector2(22, 18);
        _tip.Position = position.Min(Size - _tip.Size - new Vector2(12, 12));
    }

    private void BuildList()
    {
        PanelContainer panel = HudParts.CreateGlass(18, 20, 18);
        panel.Position = new Vector2(24, 24);
        panel.CustomMinimumSize = new Vector2(300, 0);
        AddChild(panel);
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 2);
        panel.AddChild(column);
        _title = HudParts.CreateText("PC 1", 28, 600);
        column.AddChild(_title);
        _subtitle = HudParts.CreateText("", 16, 400, UiStyle.SoftText);
        column.AddChild(_subtitle);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8), MouseFilter = MouseFilterEnum.Ignore });
        _list = HudParts.WithSeparation(new VBoxContainer(), 7);
        column.AddChild(_list);
    }

    /// <summary>The bays in the order in which they are in the rack, below them power and network.</summary>
    private void ShowModules(Pc pc, Simulation.Game game)
    {
        bool hasGpu = pc.GetParts(PartKinds.Gpu).Any();
        for (int bay = 0; bay < pc.Bays.Count; bay++)
        {
            PartId? module = pc.Bays[bay];
            bool isNeeded = !hasGpu && bay == pc.Bays.IndexOf(null);
            string kind = module == null && !isNeeded ? "any module" : game.Data.GetKind(module?.Kind ?? PartKinds.Gpu, pc.Form).Name;
            AddListRow($"Bay {bay + 1}, {kind}", module == null ? null : game.Parts.Get(module).Name, isNeeded);
        }

        foreach (string kind in new[] { PartKinds.Psu, PartKinds.Network })
        {
            AddListRow(game.Data.GetKind(kind, pc.Form).Name, pc.Parts.TryGetValue(kind, out PartId? part) ? game.Parts.Get(part).Name : null, true);
        }
    }

    private void AddListRow(string kind, string? name, bool isNeeded)
    {
        VBoxContainer entry = HudParts.WithSeparation(new VBoxContainer(), -4);
        entry.AddChild(HudParts.CreateText(kind, 13, 400, UiStyle.SoftText));
        entry.AddChild(HudParts.CreateText(name ?? (isNeeded ? "Missing" : "Free"), 17, 500, name != null ? UiStyle.Text : isNeeded ? HudParts.Warning : UiStyle.SoftText));
        _list.AddChild(entry);
    }

    private void BuildBottom()
    {
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End }, 10);
        column.SetAnchorsPreset(LayoutPreset.FullRect);
        column.OffsetBottom = -20;
        column.OffsetLeft = 24;
        column.OffsetRight = -24;
        AddChild(column);

        _messageBox = HudParts.CreateGlass(14, 18, 9);
        _messageBox.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _message = HudParts.CreateText("", 19, 500);
        _messageBox.AddChild(_message);
        column.AddChild(_messageBox);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, CardSize.Y + 6),
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            MouseFilter = MouseFilterEnum.Pass,
        };
        column.AddChild(scroll);
        CenterContainer center = HudParts.CreateCenter();
        center.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        center.SizeFlagsVertical = SizeFlags.ExpandFill;
        scroll.AddChild(center);
        VBoxContainer content = HudParts.WithSeparation(new VBoxContainer(), 0);
        center.AddChild(content);
        _row = HudParts.WithSeparation(new HBoxContainer(), 12);
        content.AddChild(_row);
        _emptyText = HudParts.CreateText("", 17, 400, UiStyle.SoftText);
        PanelContainer emptyBox = HudParts.CreateGlass(14, 18, 9);
        emptyBox.AddChild(_emptyText);
        _emptyText.VisibilityChanged += () => emptyBox.Visible = _emptyText.Visible;
        content.AddChild(emptyBox);

        _keys = HudParts.WithSeparation(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }, 12);
        column.AddChild(_keys);
    }

    private void BuildTip()
    {
        _tip = HudParts.CreateGlass(12, 14, 8, 0.94f);
        _tip.Visible = false;
        AddChild(_tip);
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), -2);
        _tip.AddChild(column);
        _tipTitle = HudParts.CreateText("", 18, 600);
        _tipText = HudParts.CreateText("", 15, 400, UiStyle.SoftText);
        column.AddChild(_tipTitle);
        column.AddChild(_tipText);
    }

    private PanelContainer CreateCard(PartInfo part, int count, bool isChosen, bool canInstall)
    {
        StyleBoxFlat box = UiStyle.CreateBox(new Color(isChosen ? UiStyle.Raised : UiStyle.Face, 0.96f), 16, 12, 10);
        box.SetBorderWidthAll(2);
        box.BorderColor = isChosen ? UiStyle.Accent : UiStyle.Line;
        PanelContainer card = HudParts.CreatePanel(box, CardSize);
        card.MouseFilter = MouseFilterEnum.Stop;
        card.MouseDefaultCursorShape = CursorShape.PointingHand;
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 0);
        column.Modulate = canInstall ? Colors.White : new Color(1, 1, 1, 0.35f);
        card.AddChild(column);
        column.AddChild(new TextureRect
        {
            Texture = _pictures.Get(part.Id),
            CustomMinimumSize = new Vector2(0, 104),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        Label name = HudParts.CreateText(count > 1 ? $"{count} x {part.Name}" : part.Name, 17, 600);
        Label value = HudParts.CreateText(PartTexts.GetValue(part), 14, 400, UiStyle.SoftText);
        foreach (Label label in new[] { name, value })
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            column.AddChild(label);
        }

        card.GuiInput += inputEvent => OnCardInput(part.Id, inputEvent);
        return card;
    }

    private void OnCardInput(PartId part, InputEvent inputEvent)
    {
        if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            if (click.Pressed)
            {
                // The cards are made again now, so the click has to be marked as used before.
                GetViewport().SetInputAsHandled();
                _pressed = part;
                CardPressed?.Invoke(part);
            }
        }
    }

    /// <summary>The card is made again while it is held down, so the way of the mouse is followed here.</summary>
    public override void _Input(InputEvent inputEvent)
    {
        if (_pressed is not { } part)
        {
            return;
        }

        if (inputEvent is InputEventMouseMotion)
        {
            CardDragged?.Invoke(part);
        }
        else if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            _pressed = null;
            CardReleased?.Invoke(part);
        }
    }
}
