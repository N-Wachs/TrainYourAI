using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>Parts, texts, fuse, cooling and places. At the side every PC with its parts.</summary>
public partial class ShopPage : InterfacePage
{
    public const string DataCategory = "data";
    public const string GarageCategory = "garage";
    public const string OwnCategory = "own";

    private const float FilterWidth = 206;
    private const float OffersX = FilterWidth + 18;
    private const float OffersWidth = 876;
    private const float PcX = OffersX + OffersWidth + 18;
    private const float PcWidth = PageWidth - PcX;
    private const float HeadHeight = 76;

    private static readonly Dictionary<string, string> PluralNames = new()
    {
        [PartKinds.Case] = "Cases", [PartKinds.Board] = "Motherboards", [PartKinds.Cpu] = "CPUs", [PartKinds.Cooler] = "CPU coolers",
        [PartKinds.Ram] = "RAM", [PartKinds.Ssd] = "SSDs", [PartKinds.Psu] = "Power supplies", [PartKinds.Gpu] = "GPUs",
    };

    private readonly Section _filters;
    private readonly Section _head;
    private readonly Section _offers;
    private readonly ScrollContainer _scroll;
    private readonly Section _pc;
    private string _category = PartKinds.Gpu;
    private int _pcIndex;

    public ShopPage(PcInterface host) : base(host)
    {
        _filters = new Section(() => "", BuildFilters);
        AddChild(_filters);
        _head = new Section(() => _category, BuildHead) { Position = new Vector2(OffersX, 0) };
        AddChild(_head);
        _offers = new Section(GetOffersKey, BuildOffers);
        _scroll = Ui.AddScroll(this, OffersX, HeadHeight, OffersWidth + 14, PageHeight - HeadHeight, _offers);
        Ui.AddPanel(this, PcX, 0, PcWidth, PageHeight);
        _pc = new Section(GetPcKey, BuildPc) { Position = new Vector2(PcX, 0) };
        AddChild(_pc);
    }

    private Pc ShownPc => Game.State.Pcs[Math.Min(_pcIndex, Game.State.Pcs.Count - 1)];

    public void ChooseCategory(string category)
    {
        _category = category;
        _scroll.ScrollVertical = 0;
        Host.RefreshSoon();
    }

    public override void Refresh()
    {
        _filters.Refresh();
        _head.Refresh();
        _offers.Refresh();
        _pc.Refresh();
    }

    // ---------- categories ----------

    private void BuildFilters(Section section)
    {
        float y = 0;
        foreach (string kind in PartKinds.All.OrderBy(kind => kind == PartKinds.Gpu ? 0 : 1))
        {
            AddFilter(section, kind, PluralNames[kind], ref y, () => !ShownPc.IsComplete && ShownPc.MissingKinds.Contains(kind) ? "" : null);
        }

        Ui.AddPanel(section, 0, y + 6, FilterWidth, 1, UiStyle.Line, 0);
        y += 14;
        AddFilter(section, DataCategory, "Training data", ref y, () => null);
        AddFilter(section, GarageCategory, "Garage", ref y, () => null);
        AddFilter(section, OwnCategory, "Your parts", ref y, () => CountOwnParts() is var count and > 0 ? count.ToString() : null);
    }

    /// <param name="getMark">Null for no mark, an empty text for a dot, or a number.</param>
    private void AddFilter(Section section, string id, string name, ref float y, Func<string?> getMark)
    {
        UiButton button = Ui.AddButton(section, "", 0, y, FilterWidth, 43, () => ChooseCategory(id), ButtonLook.Quiet);
        Label label = Ui.AddText(button, name, 18, 8, 150, 19, UiStyle.SoftText);
        UiDot dot = Ui.AddDot(button, FilterWidth - 28, 16, 11, UiStyle.Gold);
        Label number = Ui.AddText(button, "", FilterWidth - 60, 9, 42, 17, UiStyle.Gold, 600, HorizontalAlignment.Right);
        section.Track(() =>
        {
            button.SetSelected(_category == id);
            Ui.Show(label, name, _category == id ? UiStyle.Text : UiStyle.SoftText);
            string? mark = getMark();
            dot.Visible = mark == "";
            Ui.Show(number, mark ?? "");
        });
        y += 47;
    }

    private int CountOwnParts() => Game.State.Orders.Count + Game.State.Package.Count + Game.State.Inventory.Count;

    private void BuildHead(Section section)
    {
        (string title, string text) = _category switch
        {
            DataCategory => ("Training data", "Bigger models need more texts. Special texts make specialists, they are worth more."),
            GarageCategory => ("Garage", "Every running PC needs power and makes heat. More places make room for more PCs."),
            OwnCategory => ("Your parts", "Fetch packages at the garage door. Install parts by hand in a PC that is switched off."),
            _ => (PluralNames[_category], Game.Data.GetKind(_category).Tip),
        };
        Ui.AddText(section, title, 0, -2, 500, 26, null, 600);
        Ui.AddText(section, text, 0, 35, OffersWidth, 19, UiStyle.SoftText);
    }

    // ---------- offers ----------

    private string GetOffersKey()
    {
        string orders = string.Join(',', Game.State.Orders.Select(order => order.Name));
        string own = string.Join(',', Game.State.Package.Concat(Game.State.Inventory).Select(part => part.ToString()));
        return _category switch
        {
            DataCategory => $"data {string.Join(',', Game.State.DatasetIds)} {orders} {Game.State.BestParameters}",
            GarageCategory => $"garage {Game.State.FuseLevel} {Game.State.CoolingLevel} {Game.State.Pcs.Count} {orders} {Game.State.BestParameters}",
            OwnCategory => $"own {orders} {Game.State.Package.Count} {own}",
            _ => $"{_category} {_pcIndex} {string.Join(',', ShownPc.AllParts.Select(part => part.ToString()))} {orders} {own} {Game.State.BestParameters} {Game.State.FuseLevel} {Game.State.Pcs.Count}",
        };
    }

    private void BuildOffers(Section section)
    {
        float height = _category switch
        {
            DataCategory => BuildDatasets(section),
            GarageCategory => BuildGarage(section),
            OwnCategory => BuildOwnParts(section),
            _ => BuildParts(section),
        };
        section.CustomMinimumSize = new Vector2(OffersWidth, height);
    }

    private float BuildParts(Section section)
    {
        PartKind kind = Game.Data.GetKind(_category);
        bool isGpu = _category == PartKinds.Gpu;
        bool hasFreeSlot = isGpu && Enumerable.Range(0, Game.CountGpuSlots(ShownPc)).Any(slot => ShownPc.Gpus[slot] == null);
        PartId? old = isGpu ? hasFreeSlot ? null : ShownPc.Gpus.OfType<PartId>().MinBy(gpu => gpu.Tier) : ShownPc.Parts.GetValueOrDefault(_category);
        int highest = Game.GetHighestTier(_category);
        bool isEndless = kind.Growth != null;
        int first = isEndless ? Math.Max(old == null ? 0 : old.Tier + 1, highest - 2) : old == null ? 0 : old.Tier + 1;
        int last = isEndless ? highest + 1 : highest;
        if (first > last)
        {
            Panel best = Ui.AddPanel(section, 0, 0, OffersWidth, 84);
            Ui.AddText(best, $"PC {_pcIndex + 1} already has the best one there is.", 24, 26, OffersWidth - 48, 20, null, 600);
            return 84;
        }

        int columns = kind.Brands.Count;
        float width = (OffersWidth - (columns - 1) * Gap) / columns;
        float y = 0;
        for (int tier = first; tier <= last; tier++)
        {
            float height = 0;
            for (int brand = 0; brand < columns; brand++)
            {
                height = BuildPartCard(section, new PartId(_category, tier, brand), old, hasFreeSlot, tier > highest, brand * (width + Gap), y, width);
            }

            y += height + Gap;
        }

        return y - Gap;
    }

    private float BuildPartCard(Section section, PartId id, PartId? oldId, bool hasFreeSlot, bool isLocked, float x, float y, float width)
    {
        PartInfo part = Game.Parts.Get(id);
        PartInfo? old = oldId == null ? null : Game.Parts.Get(oldId);
        List<(string Name, string Value)> effects = GetEffects(part, old);
        const float side = 14;
        float inside = width - 2 * side;
        float height = 178 + effects.Count * 23 + 26 + 44 + side;
        Panel card = Ui.AddPanel(section, x, y, width, height);
        Panel picture = Ui.AddPanel(card, side, side, inside, 96, UiStyle.Field, 10);
        var image = new TextureRect
        {
            Texture = Pictures.GetPart(part), Position = new Vector2(8, 9), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
        };
        picture.AddChild(image);
        image.Size = new Vector2(inside - 16, 78);
        Ui.AddText(card, part.Name, side, 116, inside, 20, null, 600);
        Ui.AddText(card, part.Brand.Note, side, 143, inside, 15, UiStyle.SoftText);
        float top = 172;
        foreach ((string name, string value) in effects)
        {
            float nameWidth = Ui.Measure(name, 16) + 4;
            Ui.AddText(card, name, side, top, nameWidth, 16, UiStyle.SoftText);
            Ui.AddText(card, value, side + nameWidth, top, inside - nameWidth, 16, null, 400, HorizontalAlignment.Right);
            top += 23;
        }

        string? warning = isLocked ? null : GetWarning(part, old, hasFreeSlot);
        int onWay = Game.State.Orders.Count(order => order.Part == id);
        int owned = Game.State.Package.Count(other => other == id) + Game.State.Inventory.Count(other => other == id);
        string note = warning ?? (onWay > 0 ? $"{onWay} on the way" : owned > 0 ? $"{owned} in your parts" : hasFreeSlot && id.Kind == PartKinds.Gpu ? "For a free slot" : "");
        Label noteLabel = Ui.AddText(card, note, side, top + 2, inside, 15, warning != null ? UiStyle.Bad : UiStyle.Gold);
        if (warning != null)
        {
            noteLabel.MouseFilter = MouseFilterEnum.Pass;
            Ui.SetTip(noteLabel, warning);
        }

        AddBuyButton(section, card, side, height - side - 42, inside, part.Price, isLocked ? GetLockText(id) : null, () => Game.Buy(id));
        card.Modulate = new Color(1, 1, 1, isLocked ? 0.55f : 1);
        return height;
    }

    private void AddBuyButton(Section section, Panel card, float x, float y, float width, double price, string? problem, Func<bool> buy)
    {
        int size = problem == null ? 19 : 15;
        UiButton button = Ui.AddButton(card, problem ?? FormatPrice(price), x, y, width, 42, () => Host.PlaySound(buy() ? "buy" : "denied"), problem == null ? ButtonLook.Main : ButtonLook.Normal, size, "");
        if (problem != null)
        {
            button.Disabled = true;
            return;
        }

        section.Track(() =>
        {
            double missing = price - Game.State.Money;
            button.Disabled = missing > 0;
            Ui.SetTip(button, missing > 0 ? $"{NumberTexts.Money(missing)} missing" : "");
        });
    }

    private static string FormatPrice(double price) => NumberTexts.Money(price).Replace(".00", "", StringComparison.Ordinal);

    private string GetLockText(PartId id)
    {
        // The same steps as GetHighestTier in the rules.
        double factor = id.Kind == PartKinds.Ssd ? 6 : 1;
        return $"First train a model with {NumberTexts.Parameters(Math.Ceiling(Game.Parts.Get(id with { Tier = id.Tier - 1 }).Memory / factor * 0.75))}";
    }

    private static List<(string Name, string Value)> GetEffects(PartInfo part, PartInfo? old)
    {
        var effects = new List<(string, string)>();
        void Add(string name, Func<PartInfo, string> format)
        {
            string value = format(part);
            effects.Add((name, old != null && format(old) != value ? $"{format(old)} \u2192 {value}" : value));
        }

        switch (part.Id.Kind)
        {
            case PartKinds.Case:
                Add("Room for", info => $"{info.Fits} GPUs");
                Add("Less heat", info => $"{info.Cools} %");
                break;
            case PartKinds.Board:
                Add("GPU slots", info => info.Slots.ToString());
                break;
            case PartKinds.Cpu:
                Add("Finds matches", info => $"{info.Search}x");
                Add("Answers", info => $"+{info.Answers} %");
                break;
            case PartKinds.Cooler:
                Add("Less heat", info => $"{info.Cools} %");
                break;
            case PartKinds.Gpu:
                Add("VRAM", info => NumberTexts.Memory(info.Memory));
                Add("Parameters", info => NumberTexts.Parameters(info.Memory));
                Add("Speed", info => $"{info.Speed * 100:0} %");
                break;
            case PartKinds.Psu:
                Add("Provides", info => Ui.Watts(info.Provides));
                break;
            default:
                Add(part.Id.Kind == PartKinds.Ssd ? "Storage" : "RAM", info => NumberTexts.Memory(info.Memory));
                Add("Parameters", info => NumberTexts.Parameters(info.Memory));
                break;
        }

        if (part.Watts > 0)
        {
            Add("Power", info => Ui.Watts(info.Watts));
        }

        return effects;
    }

    private string? GetWarning(PartInfo part, PartInfo? old, bool hasFreeSlot)
    {
        Pc pc = ShownPc;
        if (part.Id.Kind == PartKinds.Gpu && !hasFreeSlot && old == null)
        {
            return "Needs a motherboard first";
        }

        double added = part.Watts - (old?.Watts ?? 0);
        double needed = Game.GetPcWatts(pc) + added;
        if (part.Id.Kind == PartKinds.Psu && part.Provides < Game.GetPcWatts(pc))
        {
            return $"This PC needs {Ui.Watts(Game.GetPcWatts(pc))}";
        }

        if (added > 0 && pc.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) && needed > Game.Parts.Get(psu).Provides)
        {
            return $"Power supply too weak for {Ui.Watts(needed)}";
        }

        double all = Game.State.Pcs.Sum(Game.GetPcWatts) + added;
        if (added > 0 && all > Game.FuseWatts)
        {
            return $"Fuse too small for {Ui.Watts(all)}";
        }

        if (part.Id.Kind == PartKinds.Board && pc.Parts.TryGetValue(PartKinds.Case, out PartId? pcCase) && part.Slots > Game.Parts.Get(pcCase).Fits)
        {
            return $"The case has only room for {Game.Parts.Get(pcCase).Fits} GPUs";
        }

        return null;
    }

    private float BuildDatasets(Section section)
    {
        const float width = (OffersWidth - Gap) / 2;
        const float height = 158;
        IEnumerable<Dataset> open = Game.GetOfferedDatasets().Where(dataset => !Game.OwnsDataset(dataset.Id)).OrderBy(dataset => dataset.Price);
        IEnumerable<Dataset> locked = Game.Data.Balance.Datasets.Where(dataset => Game.State.BestParameters < dataset.UnlockedFrom)
            .GroupBy(dataset => dataset.Kind).Select(group => group.MinBy(dataset => dataset.UnlockedFrom)!).OrderBy(dataset => dataset.UnlockedFrom);
        int number = 0;
        foreach (Dataset dataset in open.Concat(locked))
        {
            bool isLocked = Game.State.BestParameters < dataset.UnlockedFrom;
            bool isOrdered = Game.State.Orders.Any(order => order.DatasetId == dataset.Id);
            Panel card = Ui.AddPanel(section, number % 2 * (width + Gap), number / 2 * (height + Gap), width, height);
            Ui.AddDot(card, 18, 23, 11, UiStyle.GetKindColor(dataset.Kind));
            Ui.AddText(card, dataset.Name, 38, 13, width - 52, 20, null, 600);
            string note = DatasetChip.GetKindName(Game.Data, dataset) + (dataset.Note.Length > 0 ? $". {dataset.Note}" : "");
            Ui.AddText(card, note, 38, 41, width - 52, 15, UiStyle.SoftText);
            Ui.AddText(card, "Alone enough for", 18, 68, 160, 16, UiStyle.SoftText);
            Ui.AddText(card, NumberTexts.Parameters(dataset.Supports), width - 178, 68, 160, 16, null, 600, HorizontalAlignment.Right);
            string? problem = isOrdered ? "Downloading" : isLocked ? $"First train a model with {NumberTexts.Parameters(dataset.UnlockedFrom)}" : null;
            AddBuyButton(section, card, 14, height - 56, width - 28, dataset.Price, problem, () => Game.BuyDataset(dataset.Id));
            card.Modulate = new Color(1, 1, 1, isLocked ? 0.55f : 1);
            number++;
        }

        return (number + 1) / 2 * (height + Gap);
    }

    private float BuildGarage(Section section)
    {
        float y = 0;
        y += AddUpgrade(section, y, "Fuse", Game.Data.Balance.Fuses[Game.State.FuseLevel], Game.NextFuse, "Allows", "All PCs use", () => Ui.Watts(Game.UsedWatts), "fuse", Game.BuyFuse);
        y += AddUpgrade(section, y, "Cooling", Game.Data.Balance.Coolings[Game.State.CoolingLevel], Game.NextCooling, "Cools", "Garage now", () => $"{Game.Temperature:0} °C", "cooling", Game.BuyCooling);
        Panel card = AddGarageCard(section, y, "Places for PCs", Game.NextPlace == null ? "The garage is full" : $"A place for PC {Game.State.Pcs.Count + 1}");
        Ui.AddText(card, "PCs", 20, 74, 100, 16, UiStyle.SoftText);
        Ui.AddText(card, Game.NextPlace == null ? $"{Game.State.Pcs.Count}" : $"{Game.State.Pcs.Count} \u2192 {Game.State.Pcs.Count + 1}", 140, 74, 300, 16, null, 600);
        Ui.AddText(card, "The place is empty, a PC needs all 8 kinds of parts.", 20, 98, 520, 16, UiStyle.SoftText);
        if (Game.NextPlace is { } place)
        {
            string? problem = Game.State.BestParameters < place.UnlockedFrom ? $"First train a model with {NumberTexts.Parameters(place.UnlockedFrom)}" : null;
            AddBuyButton(section, card, OffersWidth - 20 - 290, 48, 290, place.Price, problem, BuyPlace);
        }

        return y + 142;
    }

    private bool BuyPlace()
    {
        if (!Game.BuyPlace())
        {
            return false;
        }

        // An empty place needs all parts, beginning with the case.
        _pcIndex = Game.State.Pcs.Count - 1;
        ChooseCategory(PartKinds.Case);
        return true;
    }

    private float AddUpgrade(
        Section section, float y, string title, GarageLevel now, GarageLevel? next, string effect, string use, Func<string> getUse, string id, Func<bool> buy)
    {
        Panel card = AddGarageCard(section, y, title, next == null ? $"{now.Name}, the best there is" : $"{next.Name} instead of {now.Name}");
        Ui.AddText(card, effect, 20, 74, 110, 16, UiStyle.SoftText);
        Ui.AddText(card, next == null ? Ui.Watts(now.Watts) : $"{Ui.Watts(now.Watts)} \u2192 {Ui.Watts(next.Watts)}", 140, 74, 300, 16, null, 600);
        Ui.AddText(card, use, 20, 98, 110, 16, UiStyle.SoftText);
        Label value = Ui.AddText(card, "", 140, 98, 300, 16, null, 600);
        section.Track(() => Ui.Show(value, getUse()));
        if (next != null)
        {
            bool isOrdered = Game.State.Orders.Any(order => order.Upgrade == id);
            AddBuyButton(section, card, OffersWidth - 20 - 290, 48, 290, next.Price, isOrdered ? "On its way" : null, buy);
        }

        return 142 + Gap;
    }

    private static Panel AddGarageCard(Section section, float y, string title, string text)
    {
        Panel card = Ui.AddPanel(section, 0, y, OffersWidth, 142);
        Ui.AddText(card, title, 20, 14, 400, 21, null, 600);
        Ui.AddText(card, text, 20, 43, 520, 17, UiStyle.SoftText);
        return card;
    }

    // ---------- own parts ----------

    private float BuildOwnParts(Section section)
    {
        float y = 0;
        if (CountOwnParts() == 0)
        {
            Ui.AddText(section, "Nothing here. Ordered and removed parts appear in this list.", 0, 20, OffersWidth, 19, UiStyle.SoftText);
            return 60;
        }

        foreach (Order order in Game.State.Orders)
        {
            Panel row = AddOwnRow(section, ref y, order.Part, order.Name, order.DatasetId != null ? "Downloading" : "On its way");
            UiBar bar = Ui.AddBar(row, 470, 31, 280);
            Label left = Ui.AddText(row, "", 766, 22, 90, 19, null, 600, HorizontalAlignment.Right);
            section.Track(() =>
            {
                bar.Value = 1 - order.SecondsLeft / Math.Max(1, order.SecondsTotal);
                Ui.Show(left, $"{Math.Ceiling(Math.Max(0, order.SecondsLeft))} s");
            });
        }

        foreach (PartId part in Game.State.Package)
        {
            Panel row = AddOwnRow(section, ref y, part, Game.Parts.Get(part).Name, Game.Data.GetKind(part.Kind).Name);
            Ui.AddText(row, "In the package at the garage door", 470, 22, 386, 17, UiStyle.Gold, 400, HorizontalAlignment.Right);
        }

        foreach (var group in Game.State.Inventory.GroupBy(part => part))
        {
            PartId part = group.Key;
            int count = group.Count();
            Panel row = AddOwnRow(section, ref y, part, Game.Parts.Get(part).Name + (count > 1 ? $", {count} pieces" : ""), Game.Data.GetKind(part.Kind).Name);
            UiButton sell = Ui.AddButton(row, $"Sell for {NumberTexts.Money(Game.GetSellPrice(part))}", 640, 14, 216, 44, () => Host.PlaySound(Game.Sell(part) ? "buy" : "denied"), ButtonLook.Normal, 17, "");
            sell.ConfirmText = "Really sell it?";
        }

        return y;
    }

    private Panel AddOwnRow(Section section, ref float y, PartId? part, string name, string text)
    {
        Panel row = Ui.AddPanel(section, 0, y, OffersWidth, 72);
        if (part != null)
        {
            Panel back = Ui.AddPanel(row, 10, 9, 88, 54, UiStyle.Field, 8);
            var image = new TextureRect
            {
                Texture = Pictures.GetPart(Game.Parts.Get(part)), Position = new Vector2(6, 5), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
            };
            back.AddChild(image);
            image.Size = new Vector2(76, 44);
        }

        float x = part == null ? 20 : 114;
        Ui.AddText(row, name, x, 11, 450 - x, 19, null, 600);
        Ui.AddText(row, text, x, 38, 450 - x, 15, UiStyle.SoftText);
        y += 80;
        return row;
    }

    // ---------- PCs ----------

    private string GetPcKey() =>
        $"{_pcIndex} {Game.State.Pcs.Count} {ShownPc.IsOn} {string.Join(',', ShownPc.Parts.Values)} {string.Join(',', ShownPc.Gpus)} {Game.State.BestParameters}";

    private void BuildPc(Section section)
    {
        const float side = 14;
        const float inside = PcWidth - 2 * side;
        _pcIndex = Math.Min(_pcIndex, Game.State.Pcs.Count - 1);
        Pc pc = ShownPc;
        int count = Game.State.Pcs.Count;
        float tabWidth = Math.Min(62, (inside - (count - 1) * 6) / count);
        for (int index = 0; index < count; index++)
        {
            int number = index;
            UiButton tab = Ui.AddButton(section, count > 4 ? $"{index + 1}" : $"PC {index + 1}", side + index * (tabWidth + 6), 14, tabWidth, 34, () => _pcIndex = number, ButtonLook.Normal, 16);
            tab.SetSelected(index == _pcIndex);
        }

        float y = 58;
        foreach (string kind in PartKinds.All.Where(kind => kind != PartKinds.Gpu))
        {
            AddPart(section, kind, Game.Data.GetKind(kind).Name, pc.Parts.GetValueOrDefault(kind), "missing", ref y);
        }

        int slots = Game.CountGpuSlots(pc);
        for (int slot = 0; slot < Math.Max(1, slots); slot++)
        {
            PartId? gpu = pc.Gpus[slot];
            AddPart(section, PartKinds.Gpu, slots > 1 ? $"GPU {slot + 1}" : "GPU", gpu, pc.Gpus.All(other => other == null) ? "missing" : "free slot", ref y);
        }

        const float stateY = 618;
        Ui.AddText(section, "Power", side, stateY, 80, 17);
        double provides = pc.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) ? Game.Parts.Get(psu).Provides : 0;
        double watts = Game.GetPcWatts(pc);
        Ui.AddText(section, provides > 0 ? $"{Ui.Number(watts, "N0")} of {Ui.Watts(provides)}" : Ui.Watts(watts), side + 80, stateY, inside - 80, 17, null, 400, HorizontalAlignment.Right);
        UiBar bar = Ui.AddBar(section, side, stateY + 28, inside, 10, watts > provides ? UiStyle.Bad : null);
        bar.Value = provides > 0 ? watts / provides : 0;
        Label state = Ui.AddParagraph(section, "", side, stateY + 46, inside, 16);
        state.Size = new Vector2(inside, 44);
        state.VerticalAlignment = VerticalAlignment.Center;
        section.Track(() =>
        {
            int missing = pc.MissingKinds.Count();
            string? problem = Game.GetPowerProblem(pc);
            (string text, Color color) = missing > 0 ? ($"{missing} of 8 parts missing", UiStyle.Gold)
                : problem != null ? (problem, UiStyle.Bad)
                : pc.IsOn ? ("Complete and running", UiStyle.Good) : ("Complete, but switched off", UiStyle.SoftText);
            Ui.Show(state, text, color);
        });

        if (Game.NextPlace is not { } place)
        {
            return;
        }

        bool isLocked = Game.State.BestParameters < place.UnlockedFrom;
        UiButton next = Ui.AddButton(section, isLocked ? $"PC {count + 1} from {NumberTexts.Parameters(place.UnlockedFrom)} parameters" : $"Place for PC {count + 1}, {FormatPrice(place.Price)}",
            side, 714, inside, 42, () => Host.PlaySound(BuyPlace() ? "buy" : "denied"), ButtonLook.Normal, 16, "");
        section.Track(() => next.Disabled = !Game.CanBuyPlace);
    }

    private void AddPart(Section section, string kind, string name, PartId? part, string empty, ref float y)
    {
        const float width = PcWidth - 28;
        UiButton row = Ui.AddButton(section, "", 14, y, width, 46, () => ChooseCategory(kind), ButtonLook.FieldCard);
        Ui.AddText(row, name, 12, 3, width - 24, 13, UiStyle.SoftText);
        Ui.AddText(row, part == null ? empty : Game.Parts.Get(part).Name, 12, 19, width - 24, 17, part == null ? empty == "missing" ? UiStyle.Gold : UiStyle.SoftText : UiStyle.Text);
        section.Track(() => row.SetSelected(_category == kind));
        y += 50;
    }
}
