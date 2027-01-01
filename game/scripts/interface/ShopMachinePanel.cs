using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>The side of the shop: one PC with its parts or one rack with its bays, and what it needs.</summary>
public partial class ShopMachinePanel : Panel
{
    public const float Width = 330;

    private const float Side = 14;
    private const float Inside = Width - 2 * Side;
    private const float FirstRowY = 56;

    private readonly ShopPage _shop;
    private readonly Rules _game;
    private readonly PartPictures _pictures;
    private readonly Section _content;

    public ShopMachinePanel(ShopPage shop, Rules game, PartPictures pictures)
    {
        _shop = shop;
        _game = game;
        _pictures = pictures;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", UiStyle.GetBox(UiStyle.Face, UiStyle.PanelRadius));
        _content = new Section(GetKey, Build);
        AddChild(_content);
    }

    public ShopMachinePanel() : this(null!, null!, null!)
    {
    }

    private Pc Machine => _shop.Machine;

    public void Refresh() => _content.Refresh();

    private string GetKey() =>
        $"{_shop.Category} {_game.GetMachineName(Machine)} {string.Join(',', Machine.Parts.Values)} {string.Join(',', Machine.Gpus)} {string.Join(',', Machine.Bays)} "
        + $"{_game.State.Pcs.Count} {_game.State.GarageLevel} {GetState()}";

    private void Build(Section section)
    {
        BuildTabs(section);
        if (Machine.IsServer)
        {
            BuildRack(section);
        }
        else
        {
            BuildPc(section);
        }

        BuildState(section);
    }

    private void BuildTabs(Section section)
    {
        const float gap = 6;
        int columns = Machine.IsServer ? 2 : 4;
        float width = (Inside - (columns - 1) * gap) / columns;
        int index = 0;
        foreach (Pc pc in _game.State.Pcs.Where(pc => pc.Form == Machine.Form))
        {
            UiButton tab = Ui.AddButton(section, _game.GetMachineName(pc), Side + index * (width + gap), 14, width, 34, () => _shop.ChooseMachine(pc), ButtonLook.Normal, 16, place: _shop.GetPlaceName(pc));
            tab.SetSelected(pc == Machine);
            index++;
        }
    }

    // ---------- PC ----------

    private void BuildPc(Section section)
    {
        float y = FirstRowY;
        foreach (string kind in PartKinds.All.Where(kind => kind != PartKinds.Gpu))
        {
            AddPart(section, kind, Machine.Parts.GetValueOrDefault(kind), "missing", _shop.Category == kind, ref y);
        }

        // The next GPU goes into the first free slot, otherwise it replaces the weakest one.
        List<PartId?> slots = Machine.Gpus[..Math.Max(1, _game.CountGpuSlots(Machine))];
        int target = slots.IndexOf(null) is var free and >= 0 ? free : slots.IndexOf(slots.MinBy(gpu => gpu!.Tier));
        bool hasGpu = slots.Any(gpu => gpu != null);
        for (int slot = 0; slot < slots.Count; slot++)
        {
            AddPart(section, PartKinds.Gpu, slots[slot], hasGpu ? "free slot" : "missing", _shop.Category == PartKinds.Gpu && slot == target, ref y);
        }
    }

    private void AddPart(Section section, string kind, PartId? part, string empty, bool isSelected, ref float y)
    {
        UiButton row = Ui.AddButton(section, "", Side, y, Inside, 38, () => _shop.ShowKind(kind), ButtonLook.FieldCard);
        string name = _game.Data.GetKind(kind).Name;
        float nameWidth = Ui.Measure(name, 16) + 4;
        Ui.AddText(row, name, 12, 7, nameWidth, 16, UiStyle.SoftText);
        Color color = part != null ? UiStyle.Text : empty == "missing" ? UiStyle.Gold : UiStyle.SoftText;
        Ui.AddText(row, part == null ? empty : _game.Parts.Get(part).Name, 22 + nameWidth, 7, Inside - 34 - nameWidth, 16, color, 400, HorizontalAlignment.Right);
        row.SetSelected(isSelected);
        y += 42;
    }

    // ---------- rack ----------

    private void BuildRack(Section section)
    {
        const float edge = 4;
        const float bayHeight = 65;
        const float step = bayHeight + 3;
        const float split = 9;
        const float height = RackBays.Count * step + split + 2 * edge + 5;
        var frame = new Panel { Position = new Vector2(Side, FirstRowY), Size = new Vector2(Inside, height), MouseFilter = MouseFilterEnum.Ignore };
        var frameColor = new Color("333a45");
        frame.AddThemeStyleboxOverride("panel", UiStyle.GetBox(new Color("0d0f12"), 10, frameColor, (int)edge));
        section.AddChild(frame);
        Ui.AddPanel(frame, edge, edge + 4 + Pc.BayCount * step + 2, Inside - 2 * edge, 3, frameColor, 0);

        bool isModule = _game.Data.Balance.ServerParts.Any(kind => kind.Id == _shop.Category);
        int target = isModule ? RackBays.FindTarget(Machine, _shop.Category) : -1;
        for (int bay = 0; bay < RackBays.Count; bay++)
        {
            float y = edge + 4 + bay * step + (bay >= RackBays.Power ? split : 0);
            AddBay(frame, bay, new Rect2(edge + 3, y, Inside - 2 * edge - 6, bayHeight), isModule && target < RackBays.Power).SetSelected(bay == target);
        }

        int count = Machine.GetParts(PartKinds.Gpu).Count();
        if (count > 1 && Machine.Parts.ContainsKey(PartKinds.Network))
        {
            float y = FirstRowY + height + 7;
            Ui.AddTipText(section, $"{count} GPU modules together", "The network unit connects them. A better one loses less speed.", Side, y, 17, UiStyle.Text);
            Ui.AddText(section, $"{Ui.Percent(_game.GetNetworkSpeed(Machine))} speed", Side + 200, y, Inside - 200, 17, null, 400, HorizontalAlignment.Right);
        }
    }

    /// <param name="takesCategory">A click on a free bay stays at the modules that are open, otherwise it shows GPU modules.</param>
    private UiButton AddBay(Panel frame, int bay, Rect2 box, bool takesCategory)
    {
        const float pictureWidth = 98;
        const float textX = pictureWidth + 16;
        PartId? module = RackBays.GetModule(Machine, bay);
        string kind = module?.Kind ?? (bay == RackBays.Power ? PartKinds.Psu : bay == RackBays.Network ? PartKinds.Network : takesCategory ? _shop.Category : PartKinds.Gpu);
        UiButton button = Ui.AddButton(frame, "", box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, () => _shop.ShowKind(kind), ButtonLook.FieldCard);
        string kindName = _game.Data.GetKind(kind, PartForms.Server).Name;
        float textWidth = box.Size.X - textX - 10;
        if (module == null)
        {
            Ui.AddPanel(button, 8, 8, pictureWidth, box.Size.Y - 16, new Color("0b0d10"), 4, new Color("343a44"));
            Ui.AddPanel(button, 8 + pictureWidth / 2 - 14, box.Size.Y / 2 - 2, 28, 4, new Color("1d2128"), 2);
            bool isNeeded = bay >= RackBays.Power;
            Ui.AddText(button, isNeeded ? $"{kindName} missing" : "Free bay", textX, (box.Size.Y - 23) / 2, textWidth, 16, isNeeded ? UiStyle.Gold : UiStyle.SoftText, isNeeded ? 600 : 400);
            return button;
        }

        PartInfo info = _game.Parts.Get(module);
        ShopPage.AddPicture(button, _pictures.Get(module), new Rect2(8, 4, pictureWidth, box.Size.Y - 8));
        Ui.AddText(button, kindName, textX, 9, textWidth, 16, null, 600);
        string value = ShopTexts.GetModuleValue(info);
        float valueWidth = value.Length == 0 ? 0 : Ui.Measure(value, 16) + 4;
        Ui.AddText(button, info.Name[(info.Brand.Name.Length + 1)..], textX, 32, textWidth - valueWidth - 4, 16, UiStyle.SoftText);
        Ui.AddText(button, value, textX + textWidth - valueWidth, 32, valueWidth, 16, null, 400, HorizontalAlignment.Right);
        Ui.SetTip(button, info.Name);
        return button;
    }

    // ---------- state ----------

    private (string Text, Color Color) GetState()
    {
        if (!Machine.IsComplete)
        {
            string missing = MachineTexts.GetMissing(_game, Machine);
            return (char.ToUpperInvariant(missing[0]) + missing[1..], UiStyle.Gold);
        }

        return _game.GetPowerProblem(Machine) is { } problem ? (problem, UiStyle.Bad)
            : (MachineTexts.GetState(_game, Machine), _game.IsRunning(Machine) ? UiStyle.Good : UiStyle.SoftText);
    }

    /// <summary>Built from the bottom to the top, because the text can have two lines.</summary>
    private void BuildState(Section section)
    {
        float y = InterfacePage.PageHeight - Side;
        string? next = _game.NextPlace != null ? $"Place for PC {_game.State.Pcs.Count(pc => !pc.IsServer) + 1}" : _game.NextGarage?.Name;
        if (next != null && _shop.Category != ShopPage.GarageCategory)
        {
            y -= 40;
            Ui.AddButton(section, next, Side, y, Inside, 40, () => _shop.ShowPage(ShopPage.GarageCategory), ButtonLook.Normal, 16);
            y -= 5;
        }

        (string text, Color color) = GetState();
        y -= Ui.GetTextHeight(text, Inside, 17);
        Ui.AddParagraph(section, text, Side, y, Inside, 17, color);

        double provides = Machine.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) ? _game.Parts.Get(psu).Provides : 0;
        double watts = _game.GetPcWatts(Machine);
        y -= 16;
        UiBar bar = Ui.AddBar(section, Side, y, Inside, 10, watts > provides ? UiStyle.Bad : null);
        bar.Value = provides > 0 ? watts / provides : 0;
        y -= 30;
        Ui.AddText(section, "Power", Side, y, 80, 17);
        string needs = ShopTexts.GetWatts(watts);
        Ui.AddText(section, provides > 0 ? $"{(provides < 100_000 ? needs[..^2] : needs)} of {ShopTexts.GetWatts(provides)}" : needs, Side + 80, y, Inside - 80, 17, null, 400, HorizontalAlignment.Right);
    }
}
