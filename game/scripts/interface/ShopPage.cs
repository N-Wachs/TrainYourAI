using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>Parts for PCs, modules for servers, texts, and the garage with its places, fuse and cooling. At the side the chosen machine.</summary>
public partial class ShopPage : InterfacePage
{
    public const string DataCategory = "data";
    public const string GarageCategory = "garage";
    public const string OwnCategory = "own";

    /// <summary>In front of a kind of part it means the modules for servers, for example "server:gpu".</summary>
    public const string ServerMark = "server:";

    private const float FilterWidth = 206;
    private const float OffersX = FilterWidth + 18;
    private const float OffersWidth = PageWidth - OffersX - ShopMachinePanel.Width - 18;
    private const float HeadHeight = 72;
    private const float BayTextHeight = 32;
    private const float CardSide = 14;
    private const float EffectHeight = 24;
    private const float NoteHeight = 24;
    private const float BuyHeight = 42;

    /// <summary>For the pictures of the garages: width and depth in metres and in the picture.</summary>
    private static readonly (string Size, Vector2 Picture)[] Rooms =
        [("6 x 7 m", new Vector2(120, 112)), ("8 x 8 m", new Vector2(152, 118)), ("10 x 9 m", new Vector2(184, 128)), ("10 x 9 m", new Vector2(184, 128))];

    private readonly PartPictures _pictures = new();
    private readonly Section _filters;
    private readonly Section _head;
    private readonly Section _offers;
    private readonly ScrollContainer _scroll;
    private readonly ShopMachinePanel _panel;

    /// <summary>The machine chosen last of each form.</summary>
    private readonly Dictionary<string, Pc> _machines = [];

    private string _form = PartForms.Pc;

    public ShopPage(PcInterface host) : base(host)
    {
        AddChild(_pictures);
        _filters = new Section(() => $"{_form} {HasServers}", BuildFilters);
        AddChild(_filters);
        _head = new Section(() => $"{_form} {Category} {(IsModuleCategory ? GetBayText().Text : "")}", BuildHead) { Position = new Vector2(OffersX, 0) };
        AddChild(_head);
        _offers = new Section(GetOffersKey, BuildOffers);
        _scroll = Ui.AddScroll(this, OffersX, HeadHeight, OffersWidth + 14, PageHeight - HeadHeight, _offers);
        _panel = new ShopMachinePanel(this, Game, _pictures) { Position = new Vector2(PageWidth - ShopMachinePanel.Width, 0), Size = new Vector2(ShopMachinePanel.Width, PageHeight) };
        AddChild(_panel);
    }

    /// <summary>A kind of part for the chosen form, or one of the three pages below them.</summary>
    public string Category { get; private set; } = PartKinds.Gpu;

    /// <summary>The machine at the side. New parts are compared with its parts.</summary>
    public Pc Machine => _machines.TryGetValue(_form, out Pc? pc) && Game.State.Pcs.Contains(pc) ? pc : Game.State.Pcs.First(other => other.Form == _form);

    private bool HasServers => Game.State.Pcs.Any(pc => pc.IsServer);

    private bool IsPartCategory => Category is not (DataCategory or GarageCategory or OwnCategory);

    private bool IsModuleCategory => _form == PartForms.Server && IsPartCategory;

    private PartKind Kind => Game.Data.GetKind(Category, _form);

    /// <summary>
    /// Opens a category from another page. Possible values:
    /// <list type="bullet">
    /// <item><see cref="GarageCategory"/> "garage": next garage, places for PCs, fuse and cooling</item>
    /// <item><see cref="DataCategory"/> "data": datasets</item>
    /// <item><see cref="OwnCategory"/> "own": ordered and removed parts</item>
    /// <item>a kind of <see cref="PartKinds.All"/>, for example "gpu" or "ssd": parts for PCs</item>
    /// <item><see cref="ServerMark"/> and a kind of <see cref="PartKinds.OfServers"/>, for example "server:gpu" or "server:network":
    /// modules for servers. Without a server it opens the garage, because that is where the first rack comes from.</item>
    /// </list>
    /// </summary>
    /// <param name="pc">The machine to show at the side. With a server also "gpu" means the modules.</param>
    public void ChooseCategory(string category, Pc? pc = null)
    {
        if (pc != null)
        {
            ChooseMachine(pc);
        }

        if (category is DataCategory or GarageCategory or OwnCategory)
        {
            ShowPage(category);
            return;
        }

        bool isMarked = category.StartsWith(ServerMark, StringComparison.Ordinal);
        string kind = isMarked ? category[ServerMark.Length..] : category;
        bool isServer = isMarked || kind == PartKinds.Network || pc is { IsServer: true };
        if (isServer && !HasServers)
        {
            ShowPage(GarageCategory);
            return;
        }

        _form = isServer ? PartForms.Server : PartForms.Pc;
        ShowKind(kind);
    }

    public void ChooseMachine(Pc pc)
    {
        _form = pc.Form;
        _machines[pc.Form] = pc;
        KeepValidKind();
    }

    /// <summary>Parts of this kind for the form that is chosen already.</summary>
    public void ShowKind(string kind)
    {
        ShowPage(kind);
        KeepValidKind();
    }

    public void ShowPage(string category)
    {
        Category = category;
        _scroll.ScrollVertical = 0;
        Host.RefreshSoon();
    }

    public override string Selection => $"form:{_form} category:{Category} scroll:{_scroll.ScrollVertical / 40} {GetPlaceName(Machine)}";

    /// <summary>Of the machine at the side, for <see cref="InterfacePage.Selection"/>.</summary>
    public string GetPlaceName(Pc pc) => $"~pc:{Game.State.Pcs.IndexOf(pc)}";

    public override void Refresh()
    {
        _filters.Refresh();
        _head.Refresh();
        float top = HeadHeight + (IsModuleCategory ? BayTextHeight : 0);
        if (_scroll.Position.Y != top)
        {
            _scroll.Position = new Vector2(OffersX, top);
            _scroll.Size = new Vector2(OffersWidth + 14, PageHeight - top);
        }

        _offers.Refresh();
        _panel.Refresh();
    }

    public static void AddPicture(Control parent, Texture2D picture, Rect2 box)
    {
        var image = new TextureRect
        {
            Texture = picture, Position = box.Position, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
        };
        parent.AddChild(image);
        image.Size = box.Size;
    }

    /// <summary>A server has no case and a PC has no network unit.</summary>
    private void KeepValidKind()
    {
        if (IsPartCategory && GetKinds().All(kind => kind.Id != Category))
        {
            Category = PartKinds.Gpu;
        }
    }

    private IEnumerable<PartKind> GetKinds() => _form == PartForms.Server ? Game.Data.Balance.ServerParts
        : Game.Data.Balance.Parts.OrderBy(kind => kind.Id == PartKinds.Gpu ? 0 : 1);

    // ---------- categories ----------

    private void BuildFilters(Section section)
    {
        Ui.AddPanel(section, 0, 0, FilterWidth, 45, UiStyle.Field, 12);
        const float formWidth = (FilterWidth - 12) / 2;
        Ui.AddButton(section, "PC", 4, 4, formWidth, 37, () => ChooseForm(PartForms.Pc), ButtonLook.Quiet, 18, place: $"form:{PartForms.Pc}").SetSelected(_form == PartForms.Pc);
        UiButton server = Ui.AddButton(section, "Server", 8 + formWidth, 4, formWidth, 37, () => ChooseForm(PartForms.Server), ButtonLook.Quiet, 18, place: $"form:{PartForms.Server}");
        server.SetSelected(_form == PartForms.Server);
        if (!HasServers)
        {
            server.Disabled = true;
            server.Modulate = new Color(1, 1, 1, 0.55f);
            Ui.SetTip(server, $"The {Game.Data.Balance.Garages.First(garage => garage.ServerPlaces > 0).Name.ToLowerInvariant()} brings the first server rack.");
        }

        float y = 53;
        foreach (PartKind kind in GetKinds())
        {
            AddFilter(section, kind.Id, ShopTexts.GetPluralName(kind, _form), ref y, () => Machine.MissingKinds.Contains(kind.Id) ? "" : null);
        }

        Ui.AddPanel(section, 0, y + 5, FilterWidth, 1, UiStyle.Line, 0);
        y += 13;
        AddFilter(section, DataCategory, "Training data", ref y, () => null);
        AddFilter(section, GarageCategory, "Garage", ref y, () => null);
        AddFilter(section, OwnCategory, "Your parts", ref y, () => CountOwnParts() is var count and > 0 ? count.ToString() : null);
    }

    private void ChooseForm(string form)
    {
        _form = form;
        _scroll.ScrollVertical = 0;
        KeepValidKind();
    }

    /// <param name="getMark">Null for no mark, an empty text for a dot, or a number.</param>
    private void AddFilter(Section section, string id, string name, ref float y, Func<string?> getMark)
    {
        UiButton button = Ui.AddButton(section, "", 0, y, FilterWidth, 41, () => ShowPage(id), ButtonLook.Quiet, place: $"category:{id}");
        Label label = Ui.AddText(button, name, 18, 7, FilterWidth - 18 - 25, 19, UiStyle.SoftText);
        UiDot dot = Ui.AddDot(button, FilterWidth - 25, 15, 11, UiStyle.Gold);
        Label number = Ui.AddText(button, "", FilterWidth - 60, 8, 46, 17, UiStyle.Gold, 600, HorizontalAlignment.Right);
        section.Track(() =>
        {
            button.SetSelected(Category == id);
            Ui.Show(label, name, Category == id ? UiStyle.Text : UiStyle.SoftText);
            string? mark = getMark();
            dot.Visible = mark == "";
            Ui.Show(number, mark ?? "");
        });
        y += 44;
    }

    private int CountOwnParts() => Game.State.Orders.Count + Game.State.Package.Count + Game.State.Inventory.Count;

    private void BuildHead(Section section)
    {
        (string title, string text) = Category switch
        {
            DataCategory => ("Training data", "Bigger models need more texts. Special texts make specialists, they are worth more."),
            GarageCategory => ("Garage", "A bigger garage has more places. Fuse and cooling can always be improved."),
            OwnCategory => ("Your parts", "Fetch packages at the garage door. Install parts by hand in a machine that is switched off."),
            _ => (ShopTexts.GetPluralName(Kind, _form), Kind.Tip),
        };
        Ui.AddDisplay(section, title, 0, -1, 600, 26);
        Ui.AddText(section, text, 0, 33, OffersWidth, 18, UiStyle.SoftText);
        if (IsModuleCategory)
        {
            (string bayText, Color color) = GetBayText();
            Ui.AddText(section, bayText, 0, 67, OffersWidth, 18, color);
        }
    }

    // ---------- offers ----------

    private string GetOffersKey()
    {
        string orders = string.Join(',', Game.State.Orders.Select(order => order.Name));
        string own = string.Join(',', Game.State.Package.Concat(Game.State.Inventory).Select(part => part.ToString()));
        return Category switch
        {
            DataCategory => $"data {string.Join(',', Game.State.DatasetIds)} {orders} {Game.State.BestParameters}",
            GarageCategory => $"garage {Game.State.GarageLevel} {Game.State.FuseLevel} {Game.State.CoolingLevel} {Game.State.Pcs.Count} {orders} {Game.State.BestParameters}",
            OwnCategory => $"own {orders} {Game.State.Package.Count} {own}",
            _ => $"{_form} {Category} {Game.GetMachineName(Machine)} {string.Join('|', Game.State.Pcs.Select(pc => string.Join(',', pc.AllParts)))} "
                + $"{Game.CountGpuSlots(Machine)} {orders} {own} {Game.State.BestParameters} {Game.State.FuseLevel}",
        };
    }

    private void BuildOffers(Section section)
    {
        float height = Category switch
        {
            DataCategory => BuildDatasets(section),
            GarageCategory => BuildGarage(section),
            OwnCategory => BuildOwnParts(section),
            _ => BuildParts(section),
        };
        section.CustomMinimumSize = new Vector2(OffersWidth, height);
    }

    private Panel AddCard(Section section, float x, float y, float width, float height, bool isLocked = false)
    {
        Panel card = Ui.AddPanel(section, x, y, width, height);
        card.Modulate = new Color(1, 1, 1, isLocked ? 0.55f : 1);
        return card;
    }

    /// <param name="problem">Why it cannot be bought at all. Missing money is shown by itself.</param>
    private void AddBuyButton(Section section, Panel card, float x, float y, float width, double price, string? problem, Func<bool> buy)
    {
        UiButton button = Ui.AddButton(card, problem ?? ShopTexts.GetPrice(price), x, y, width, BuyHeight, () => Host.PlaySound(buy() ? "buy" : "denied"),
            problem == null ? ButtonLook.Main : ButtonLook.Normal, problem == null ? 19 : 16, "");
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

    // ---------- parts and modules ----------

    /// <summary>What a new part of the open category would replace in this machine, null if it only fills a gap.</summary>
    private PartId? FindReplaced(Pc machine)
    {
        if (_form == PartForms.Server)
        {
            return RackBays.FindTarget(machine, Category) is var bay and >= 0 ? RackBays.GetModule(machine, bay) : null;
        }

        return Category != PartKinds.Gpu ? machine.Parts.GetValueOrDefault(Category)
            : Game.HasGap(machine, PartKinds.Gpu) ? null : machine.Gpus.OfType<PartId>().MinBy(gpu => gpu.Tier);
    }

    /// <summary>The machine a part of this tier is for: the chosen one, or another one if the chosen one already has something as good.</summary>
    private Pc FindUser(int tier)
    {
        bool Helps(Pc pc) => FindReplaced(pc) is not { } old || old.Tier < tier;
        return Helps(Machine) ? Machine : Game.State.Pcs.Find(pc => pc.Form == _form && Helps(pc)) ?? Machine;
    }

    private float BuildParts(Section section)
    {
        int highest = Game.GetHighestTier(Category, _form);
        IReadOnlyList<int> tiers = Game.GetOfferedTiers(Category, _form);
        if (tiers.Count == 0)
        {
            Panel best = AddCard(section, 0, 0, OffersWidth, 84);
            Ui.AddText(best, $"{(Game.State.Pcs.Count(pc => pc.Form == _form) == 1 ? $"{Game.GetMachineName(Machine)} already has" : $"All your {(_form == PartForms.Server ? "servers" : "PCs")} already have")} the best one there is.", 24, 26, OffersWidth - 48, 20, null, 600);
            return 84;
        }

        // Four brands do not fit next to each other, so their cards are flat and stand in pairs.
        int brands = Kind.Brands.Count;
        bool isFlat = brands > 3;
        int columns = isFlat ? 2 : brands;
        float width = (OffersWidth - (columns - 1) * Gap) / columns;
        float y = 0;
        foreach (int tier in tiers)
        {
            Pc user = FindUser(tier);
            PartId? old = FindReplaced(user);
            for (int start = 0; start < brands; start += columns)
            {
                PartId[] row = [.. Enumerable.Range(start, Math.Min(columns, brands - start)).Select(brand => new PartId(Category, tier, brand, _form))];
                bool hasNotes = row.Any(id => GetNote(id, old, user, tier > highest) != null);
                float height = 0;
                for (int column = 0; column < row.Length; column++)
                {
                    height = AddPartCard(section, row[column], old, user, tier > highest, hasNotes, column * (width + Gap), y, width, isFlat);
                }

                y += height + Gap;
            }
        }

        return y - Gap;
    }

    private float AddPartCard(Section section, PartId id, PartId? oldId, Pc user, bool isLocked, bool hasNotes, float x, float y, float width, bool isFlat)
    {
        PartInfo part = Game.Parts.Get(id);
        List<(string Name, string Value)> effects = ShopTexts.GetEffects(part, oldId == null ? null : Game.Parts.Get(oldId));
        float textX = isFlat ? 156 : CardSide;
        float textY = isFlat ? 13 : 116;
        float textWidth = width - textX - CardSide;
        float buyY = textY + 60 + effects.Count * EffectHeight + (hasNotes ? NoteHeight : 0) + 8;
        float height = buyY + BuyHeight + CardSide;
        Panel card = AddCard(section, x, y, width, height, isLocked);

        var pictureSize = new Vector2(isFlat ? 128 : width - 2 * CardSide, isFlat ? buyY - 8 - CardSide : 96);
        Panel back = Ui.AddPanel(card, CardSide, CardSide, pictureSize.X, pictureSize.Y, UiStyle.Field, 10);
        AddPicture(back, _pictures.Get(id), new Rect2(4, 4, pictureSize.X - 8, pictureSize.Y - 8));

        Ui.AddText(card, part.Name, textX, textY, textWidth, 20, null, 600);
        Ui.AddText(card, part.Brand.Note, textX, textY + 29, textWidth, 16, UiStyle.SoftText);
        float top = textY + 60;
        foreach ((string name, string value) in effects)
        {
            float nameWidth = Ui.Measure(name, 16) + 4;
            Ui.AddText(card, name, textX, top, nameWidth, 16, UiStyle.SoftText);
            Ui.AddText(card, value, textX + nameWidth, top, textWidth - nameWidth, 16, null, 400, HorizontalAlignment.Right);
            top += EffectHeight;
        }

        if (GetNote(id, oldId, user, isLocked) is var (note, color))
        {
            Label label = Ui.AddText(card, note, textX, top, textWidth, 16, color);
            label.MouseFilter = MouseFilterEnum.Pass;
            Ui.SetTip(label, note);
        }

        AddBuyButton(section, card, CardSide, buyY, width - 2 * CardSide, part.Price, isLocked ? ShopTexts.GetUnlock(Game.GetUnlockSize(id)) : null, () => Game.Buy(id));
        return height;
    }

    /// <summary>A warning, or how many of these the player has already. A warning never blocks the purchase.</summary>
    private (string Text, Color Color)? GetNote(PartId id, PartId? oldId, Pc user, bool isLocked)
    {
        if (isLocked)
        {
            return null;
        }

        string name = Game.GetMachineName(user);
        bool isForOther = user != Machine;
        if (GetWarning(Game.Parts.Get(id), oldId == null ? null : Game.Parts.Get(oldId), user) is { } warning)
        {
            return (isForOther && !warning.StartsWith(name, StringComparison.Ordinal) ? $"{name}: {warning}" : warning, UiStyle.Bad);
        }

        int onWay = Game.State.Orders.Count(order => order.Part == id);
        int owned = Game.State.Package.Concat(Game.State.Inventory).Count(other => other == id);
        string text = onWay > 0 ? $"{onWay} on the way" : owned > 0 ? $"{owned} in your parts"
            : id is { Kind: PartKinds.Gpu, Form: PartForms.Pc } && oldId == null && user.Gpus.Any(gpu => gpu != null) ? "For a free slot" : "";
        if (isForOther)
        {
            text = text.Length == 0 ? $"For {name}" : $"{name}: {char.ToLowerInvariant(text[0])}{text[1..]}";
        }

        return text.Length > 0 ? (text, UiStyle.Gold) : null;
    }

    private string? GetWarning(PartInfo part, PartInfo? old, Pc machine)
    {
        if (machine.IsServer && !HasBayAnywhere)
        {
            return "No rack has a bay for it";
        }

        if (part.Id.Kind == PartKinds.Gpu && !machine.IsServer && !machine.Parts.ContainsKey(PartKinds.Board))
        {
            return "Needs a motherboard first";
        }

        double now = Game.GetPcWatts(machine);
        if (part.Id.Kind == PartKinds.Psu)
        {
            return part.Provides < now ? $"{Game.GetMachineName(machine)} needs {ShopTexts.GetWatts(now)}" : null;
        }

        double added = part.Watts - (old?.Watts ?? 0);
        if (added > 0 && machine.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) && now + added > Game.Parts.Get(psu).Provides)
        {
            return $"{Game.Data.GetKind(PartKinds.Psu, _form).Name} too weak for {ShopTexts.GetWatts(now + added)}";
        }

        double all = Game.State.Pcs.Sum(Game.GetPcWatts) + added;
        if (added > 0 && all > Game.FuseWatts)
        {
            return $"Fuse too small for {ShopTexts.GetWatts(all)}";
        }

        if (part.Id.Kind == PartKinds.Board && machine.Parts.TryGetValue(PartKinds.Case, out PartId? pcCase) && part.Slots > Game.Parts.Get(pcCase).Fits)
        {
            return $"The case has only room for {Game.Parts.Get(pcCase).Fits} GPUs";
        }

        return null;
    }

    private bool HasBayAnywhere => Game.State.Pcs.Any(pc => pc.IsServer && RackBays.FindTarget(pc, Category) >= 0);

    /// <summary>Where a new module of the open category goes.</summary>
    private (string Text, Color Color) GetBayText()
    {
        string server = Game.GetMachineName(Machine);
        string kind = ShopTexts.GetNameInSentence(Kind);
        int target = RackBays.FindTarget(Machine, Category);
        PartId? old = target < 0 ? null : RackBays.GetModule(Machine, target);
        if (target >= RackBays.Power)
        {
            return old != null ? ($"Replaces the {Game.Parts.Get(old).Name} in {server}.", UiStyle.SoftText)
                : ($"{server} has no {kind} yet, it cannot run without one.", UiStyle.Gold);
        }

        if (old != null)
        {
            return ($"{server} is full. A new one replaces its weakest {kind}, {Game.Parts.Get(old).Name}.", UiStyle.Gold);
        }

        if (target >= 0)
        {
            int free = Machine.Bays.Count(bay => bay == null);
            return ($"Goes into a free bay of {server}, {free} of {Pc.BayCount} {(free == 1 ? "is" : "are")} free.", UiStyle.SoftText);
        }

        string rest = Game.State.Pcs.Find(pc => pc.IsServer && RackBays.FindTarget(pc, Category) >= 0) is { } other
            ? $"{Game.GetMachineName(other)} has room for one." : "You can buy one, but first take another module out.";
        return ($"{server} is full and has no {kind}. {rest}", UiStyle.Gold);
    }

    // ---------- datasets ----------

    private float BuildDatasets(Section section)
    {
        const float width = (OffersWidth - Gap) / 2;
        const float height = 158;
        IEnumerable<Dataset> open = Game.GetOfferedDatasets().Where(dataset => !Game.OwnsDataset(dataset.Id)).OrderBy(dataset => dataset.Supports);
        IEnumerable<Dataset> locked = Game.Data.Balance.Kinds.Select(kind => FindNextDataset(kind.Id)).OrderBy(dataset => dataset.UnlockedFrom);
        int number = 0;
        foreach (Dataset dataset in open.Concat(locked))
        {
            bool isLocked = Game.State.BestParameters < dataset.UnlockedFrom;
            bool isOrdered = Game.State.Orders.Any(order => order.DatasetId == dataset.Id);
            Panel card = AddCard(section, number % 2 * (width + Gap), number / 2 * (height + Gap), width, height, isLocked);
            Ui.AddDot(card, 18, 22, 11, UiStyle.GetKindColor(dataset.Kind));
            Label name = Ui.AddText(card, dataset.Name, 38, 12, width - 52, 20, null, 600);
            name.MouseFilter = MouseFilterEnum.Pass;
            Ui.SetTip(name, dataset.Name);
            string note = DatasetChip.GetKindName(Game.Data, dataset) + (dataset.Note.Length > 0 ? $". {dataset.Note}" : "");
            Ui.AddText(card, note, 38, 40, width - 52, 16, UiStyle.SoftText);
            Ui.AddText(card, "Alone enough for", 18, 68, 160, 16, UiStyle.SoftText);
            Ui.AddText(card, NumberTexts.Parameters(dataset.Supports), width - 178, 68, 160, 16, null, 600, HorizontalAlignment.Right);
            string? problem = isOrdered ? "Downloading" : isLocked ? ShopTexts.GetUnlock(dataset.UnlockedFrom) : null;
            AddBuyButton(section, card, CardSide, height - CardSide - BuyHeight, width - 2 * CardSide, dataset.Price, problem, () => Game.BuyDataset(dataset.Id));
            number++;
        }

        return (number + 1) / 2 * (height + Gap) - Gap;
    }

    /// <summary>The first dataset of a kind that is still locked, after the written ones an endless one.</summary>
    private Dataset FindNextDataset(string kind)
    {
        double best = Game.State.BestParameters;
        Dataset? next = Game.Data.Balance.Datasets.Where(dataset => dataset.Kind == kind && best < dataset.UnlockedFrom).MinBy(dataset => dataset.UnlockedFrom);
        for (int index = 0; next == null; index++)
        {
            Dataset future = Game.Data.GetDataset(GameData.GetFutureId(kind, index));
            next = best < future.UnlockedFrom ? future : null;
        }

        return next;
    }

    // ---------- garage ----------

    private float BuildGarage(Section section)
    {
        const float garageWidth = (OffersWidth - Gap) / 2;
        const float garageHeight = 232;
        List<GarageSize> garages = Game.Data.Balance.Garages;
        for (int level = 0; level < garages.Count; level++)
        {
            AddGarageCard(section, level, new Rect2(level % 2 * (garageWidth + Gap), level / 2 * (garageHeight + Gap), garageWidth, garageHeight));
        }

        const float width = (OffersWidth - 2 * Gap) / 3;
        const float height = 206;
        float y = (garages.Count + 1) / 2 * (garageHeight + Gap);
        AddPlaceCard(section, new Rect2(0, y, width, height));
        AddUpgradeCard(section, new Rect2(width + Gap, y, width, height), "Fuse", Game.Fuse, Game.NextFuse,
            () => $"All machines use {ShopTexts.GetWatts(Game.UsedWatts)}", "fuse", Game.BuyFuse);
        AddUpgradeCard(section, new Rect2(2 * (width + Gap), y, width, height), "Cooling", Game.Cooling, Game.NextCooling,
            () => $"The garage has {Game.Temperature:0} °C now", "cooling", Game.BuyCooling);
        return y + height;
    }

    private void AddGarageCard(Section section, int level, Rect2 box)
    {
        GarageSize garage = Game.Data.Balance.Garages[level];
        int now = Game.State.GarageLevel;
        bool isHere = level == now;
        bool isLocked = level > now && (level > now + 1 || Game.State.BestParameters < garage.UnlockedFrom);
        Panel card = AddCard(section, box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, isLocked);
        if (isHere)
        {
            card.AddThemeStyleboxOverride("panel", UiStyle.GetBox(UiStyle.Face, UiStyle.PanelRadius, UiStyle.Accent, 3));
        }

        (string size, Vector2 room) = Rooms[Math.Min(level, Rooms.Length - 1)];
        Panel back = Ui.AddPanel(card, CardSide, CardSide, 206, 154, UiStyle.Field, 10);
        int pcs = isHere ? Game.State.Pcs.Count(pc => !pc.IsServer) : 0;
        int servers = isHere ? Game.State.Pcs.Count(pc => pc.IsServer) : 0;
        back.AddChild(new GaragePlan(room, garage.PcPlaces, garage.ServerPlaces, pcs, servers) { Size = back.Size });

        const float textX = 236;
        float textWidth = box.Size.X - textX - CardSide;
        Ui.AddText(card, garage.Name, textX, 20, textWidth, 20, null, 600);
        string racks = $"{garage.ServerPlaces} server rack{(garage.ServerPlaces == 1 ? "" : "s")}";
        Ui.AddText(card, garage.ServerPlaces == 0 ? $"Room for {garage.PcPlaces} PCs" : $"{garage.PcPlaces} PCs and {racks}", textX, 52, textWidth, 16, UiStyle.SoftText);
        Ui.AddText(card, $"About {size}", textX, 78, textWidth, 16, UiStyle.SoftText);

        float buyY = box.Size.Y - CardSide - BuyHeight;
        float buyWidth = box.Size.X - 2 * CardSide;
        if (level <= now)
        {
            Ui.AddText(card, isHere ? "You are here" : "You were here before", CardSide, buyY + 7, buyWidth, 19, isHere ? UiStyle.Accent : UiStyle.SoftText, 600, HorizontalAlignment.Center);
            return;
        }

        string? problem = level > now + 1 ? $"After the {Game.Data.Balance.Garages[level - 1].Name.ToLowerInvariant()}" : isLocked ? ShopTexts.GetUnlock(garage.UnlockedFrom) : null;
        AddBuyButton(section, card, CardSide, buyY, buyWidth, garage.Price, problem, Game.BuyGarage);
    }

    private void AddPlaceCard(Section section, Rect2 box)
    {
        int pcs = Game.State.Pcs.Count(pc => !pc.IsServer);
        PcPlace? next = Game.NextPlace;
        string text = next != null ? $"Room for PC {pcs + 1}. It is empty, a PC needs all {PartKinds.All.Count} kinds of parts."
            : Game.NextGarage is { } bigger && bigger.PcPlaces > Game.Garage.PcPlaces ? $"All places are used. The {bigger.Name.ToLowerInvariant()} has {bigger.PcPlaces}." : "All places are used.";
        Panel card = AddSmallCard(section, box, "Places for PCs", $"{pcs} of {Game.Garage.PcPlaces}");
        Ui.AddParagraph(card, text, 18, 75, box.Size.X - 36, 16);
        if (next != null)
        {
            string? problem = Game.State.BestParameters < next.UnlockedFrom ? ShopTexts.GetUnlock(next.UnlockedFrom) : null;
            AddBuyButton(section, card, 18, box.Size.Y - 16 - BuyHeight, box.Size.X - 36, next.Price, problem, BuyPlace);
        }
    }

    private void AddUpgradeCard(Section section, Rect2 box, string title, GarageLevel now, GarageLevel? next, Func<string> getUse, string id, Func<bool> buy)
    {
        Panel card = AddSmallCard(section, box, title, next == null ? ShopTexts.GetWatts(now.Watts) : $"{ShopTexts.GetWatts(now.Watts)} \u2192 {ShopTexts.GetWatts(next.Watts)}");
        Ui.AddText(card, next?.Name ?? now.Name, 18, 77, box.Size.X - 36, 16, UiStyle.SoftText);
        Label use = Ui.AddText(card, "", 18, 103, box.Size.X - 36, 16, UiStyle.SoftText);
        section.Track(() => Ui.Show(use, getUse()));
        if (next != null)
        {
            bool isOrdered = Game.State.Orders.Any(order => order.Upgrade == id);
            AddBuyButton(section, card, 18, box.Size.Y - 16 - BuyHeight, box.Size.X - 36, next.Price, isOrdered ? "On its way" : null, buy);
        }
    }

    private Panel AddSmallCard(Section section, Rect2 box, string title, string value)
    {
        Panel card = AddCard(section, box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
        Ui.AddText(card, title, 18, 14, box.Size.X - 36, 20, null, 600);
        Ui.AddText(card, value, 18, 46, box.Size.X - 36, 19, null, 600);
        return card;
    }

    private bool BuyPlace()
    {
        if (!Game.BuyPlace())
        {
            return false;
        }

        // An empty place needs all parts, beginning with the case.
        ChooseMachine(Game.State.Pcs.Last(pc => !pc.IsServer));
        ShowKind(PartKinds.Case);
        return true;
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
            bar.ShowFlow = true;
            Label left = Ui.AddText(row, "", 766, 22, 90, 19, null, 600, HorizontalAlignment.Right);
            section.Track(() =>
            {
                bar.Value = 1 - order.SecondsLeft / Math.Max(1, order.SecondsTotal);
                Ui.Show(left, $"{Math.Ceiling(Math.Max(0, order.SecondsLeft))} s");
            });
        }

        foreach (var group in Game.State.Package.GroupBy(part => part))
        {
            Panel row = AddOwnRow(section, ref y, group.Key, GetCountedName(group), Game.Data.GetKind(group.Key.Kind, group.Key.Form).Name);
            Ui.AddText(row, "In the package at the garage door", 470, 22, 386, 17, UiStyle.Gold, 400, HorizontalAlignment.Right);
        }

        foreach (var group in Game.State.Inventory.GroupBy(part => part))
        {
            PartId part = group.Key;
            Panel row = AddOwnRow(section, ref y, part, GetCountedName(group), Game.Data.GetKind(part.Kind, part.Form).Name);
            UiButton sell = Ui.AddButton(row, $"Sell for {NumberTexts.Money(Game.GetSellPrice(part))}", 640, 14, 216, 44, () => Host.PlaySound(Game.Sell(part) ? "buy" : "denied"), ButtonLook.Normal, 17, "");
            sell.ConfirmText = "Really sell it?";
        }

        return y - 8;
    }

    private string GetCountedName(IGrouping<PartId, PartId> parts) => Game.Parts.Get(parts.Key).Name + (parts.Count() > 1 ? $", {parts.Count()} pieces" : "");

    private Panel AddOwnRow(Section section, ref float y, PartId? part, string name, string text)
    {
        Panel row = AddCard(section, 0, y, OffersWidth, 72);
        if (part != null)
        {
            Panel back = Ui.AddPanel(row, 10, 7, 90, 58, UiStyle.Field, 8);
            AddPicture(back, _pictures.Get(part), new Rect2(4, 3, 82, 52));
        }

        float x = part == null ? 20 : 116;
        Ui.AddText(row, name, x, 11, 450 - x, 19, null, 600);
        Ui.AddText(row, text, x, 38, 450 - x, 16, UiStyle.SoftText);
        y += 80;
        return row;
    }
}
