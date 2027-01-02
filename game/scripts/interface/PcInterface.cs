using Godot;
using TrainYourAI.Game.Online;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>
/// The whole interface of the PC: status at the top, dock at the left, one page, the next goal at the bottom.
/// It shows the state of the game and sends commands, somebody else has to call Step of the game.
/// Always 1600 x 900 in its own coordinates.
/// </summary>
public partial class PcInterface : Control
{
    private const double RefreshSeconds = 0.1;
    private const float PageX = 134;
    private const float PageY = 80;
    private static readonly Vector2 TrainingFlamePosition = new(PageX + RatingView.ViewWidth - 176, PageY + 8);
    private static readonly Vector2 CornerFlamePosition = new(1510, 3);
    private static readonly Vector2 CornerFlameScale = new(0.78f, 0.78f);

    private readonly Rules? _game;
    private readonly Dictionary<InterfacePageId, InterfacePage> _pages = [];
    private readonly Dictionary<InterfacePageId, UiDot> _badges = [];
    private readonly List<Action> _updates = [];
    private readonly Dictionary<InterfacePageId, DockArrows> _dockArrows = [];
    private readonly Dictionary<int, PlayerCursor> _cursors = [];
    private Section _orders = null!;
    private MessageBox _messages = null!;
    private TipBox _tips = null!;
    private StreakFlame _flame = null!;
    private TrainingRun? _flameRun;
    private Tween? _flameTween;
    private bool _isFlameInCorner;
    private bool _isRefreshNeeded = true;
    private double _sinceRefresh;
    private int _testCount;

    /// <summary>A guest has kept this model, but the answer of the host is not there yet.</summary>
    private int? _keptModelId;

    private readonly HashSet<UiButton> _places = [];
    private bool _hasNewPlaces;

    /// <summary>What the other players on this page have chosen, as it is shown at the buttons.</summary>
    private (Color Color, string Selection)[] _shownChoices = [];
    private Func<PlanEdit, bool>? _editPlan;
    private Func<int, Color>? _getPlayerColor;
    private TrainingPlan? _plan;
    private int _shownPlan;

    public PcInterface(Rules game)
    {
        _game = game;
        _plan = new TrainingPlan(game);
    }

    public PcInterface()
    {
    }

    /// <summary>
    /// Short names: click, hover, token_hit, token_wrong, token_done, rate, streak, buy, denied, release, test_done.
    /// </summary>
    public event Action<string>? SoundRequested;

    public Rules Game => _game ?? throw new InvalidOperationException("The interface was created without a game");

    public InterfacePageId CurrentPage { get; private set; }

    /// <summary>See <see cref="InterfacePage.Selection"/>.</summary>
    public string Selection => _pages.TryGetValue(CurrentPage, out InterfacePage? page) ? page.Selection : "";

    /// <summary>What is chosen for the next training, in a lobby by all players together.</summary>
    public TrainingPlan Plan => _plan ?? throw new InvalidOperationException("The interface was created without a game");

    /// <summary>The own number in the lobby, 0 in a solo game.</summary>
    public int PlayerNumber { get; private set; }

    /// <summary>The player wants to see the tokens in the answers of the AI. Kept while the game runs.</summary>
    public bool ShowsTokens { get; set; }

    /// <summary>The tests of the last training, still needed for the result when the training is over.</summary>
    public IReadOnlyList<string> LastTests { get; private set; } = [];

    public static PcInterface? Find(Node node)
    {
        for (Node? current = node; current != null; current = current.GetParent())
        {
            if (current is PcInterface host)
            {
                return host;
            }
        }

        return null;
    }

    /// <summary>In a lobby the plan belongs to the session, which also carries out the changes. Before the first page is shown.</summary>
    public void SharePlan(TrainingPlan plan, Func<PlanEdit, bool> edit, int playerNumber, Func<int, Color> getPlayerColor)
    {
        _plan = plan;
        _editPlan = edit;
        PlayerNumber = playerNumber;
        _getPlayerColor = getPlayerColor;
    }

    /// <returns>False if it is not possible, for example because another player holds this slider.</returns>
    public bool EditPlan(PlanEdit edit) => _editPlan?.Invoke(edit) ?? Plan.Apply(edit, PlayerNumber);

    public Color GetPlayerColor(int number) => _getPlayerColor?.Invoke(number) ?? UiStyle.Accent;

    /// <summary>A button with a <see cref="UiButton.PlaceName"/> shows who has chosen it.</summary>
    public void AddPlace(UiButton button)
    {
        _places.Add(button);

        // Not at once, because the lines have to lie above everything that is still added to the button.
        _hasNewPlaces = true;
    }

    public void RemovePlace(UiButton button) => _places.Remove(button);

    /// <summary>The cursors of the other players who sit at the PC. Every frame in a lobby.</summary>
    public void ShowOthers(IReadOnlyList<OtherCursor> others)
    {
        foreach ((InterfacePageId id, DockArrows arrows) in _dockArrows)
        {
            arrows.Show([.. others.Where(other => other.Page == id.ToString()).Select(other => other.Color)]);
            arrows.Position = new Vector2(84 - 16, _badges[id].Visible ? 27 : 9);
        }

        OtherCursor[] here = [.. others.Where(other => other.Page == CurrentPage.ToString())];
        foreach (int number in _cursors.Keys.Where(number => here.All(other => other.Number != number)).ToArray())
        {
            _cursors[number].QueueFree();
            _cursors.Remove(number);
        }

        string selection = Selection;
        foreach (OtherCursor other in here)
        {
            if (!_cursors.TryGetValue(other.Number, out PlayerCursor? cursor))
            {
                _cursors[other.Number] = cursor = new PlayerCursor(other.Color, other.Name);
                AddChild(cursor);
            }

            cursor.Show(other.Position, Choices.ShowTheSame(other.Selection, selection));
        }

        ShowChoices([.. here.Select(other => (other.Color, other.Selection))]);
    }

    /// <summary>The lines at the buttons. Only after a change, because there are many buttons and this is called every frame.</summary>
    private void ShowChoices((Color Color, string Selection)[] choices)
    {
        if (!_hasNewPlaces && choices.SequenceEqual(_shownChoices))
        {
            return;
        }

        _hasNewPlaces = false;
        _shownChoices = choices;
        (Color Color, IReadOnlyList<string> Names)[] players = [.. choices.Select(choice => (choice.Color, Choices.GetNames(choice.Selection)))];
        foreach (UiButton button in _places)
        {
            button.ShowPlayers([.. players.Where(player => player.Names.Contains(button.PlaceName)).Select(player => player.Color)]);
        }
    }

    /// <summary>A small message at the top right.</summary>
    public void ShowMessage(string title, string text) => _messages?.ShowMessage(title, text);

    public void PlaySound(string name) => SoundRequested?.Invoke(name);

    /// <summary>The next frame shows the new state, without waiting for the usual pause.</summary>
    public void RefreshSoon() => _isRefreshNeeded = true;

    public void OpenPage(InterfacePageId id)
    {
        if (_game == null)
        {
            return;
        }

        CurrentPage = id;
        foreach ((InterfacePageId other, InterfacePage page) in _pages)
        {
            page.Visible = other == id;
            page.ProcessMode = other == id ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        }

        InterfacePage open = _pages[id];
        open.Open();
        open.Modulate = new Color(1, 1, 1, 0.3f);
        open.CreateTween().TweenProperty(open, "modulate:a", 1f, 0.12);
        RefreshSoon();
    }

    /// <param name="category">See <see cref="ShopPage.ChooseCategory"/>.</param>
    /// <param name="pc">The machine that needs something, the shop then shows it at the side.</param>
    public void OpenShop(string category, Pc? pc = null)
    {
        ((ShopPage)_pages[InterfacePageId.Shop]).ChooseCategory(category, pc);
        OpenPage(InterfacePageId.Shop);
    }

    public void OpenMarket(AiModel model)
    {
        ((MarketPage)_pages[InterfacePageId.Market]).ChooseModel(model);
        OpenPage(InterfacePageId.Market);
    }

    /// <summary>For a guest: as soon as the host has put the finished model to the others.</summary>
    public void OpenMarketWhenKept(int modelId) => _keptModelId = modelId;

    public void OpenContracts()
    {
        ((MarketPage)_pages[InterfacePageId.Market]).ShowContracts();
        OpenPage(InterfacePageId.Market);
    }

    /// <summary>The page of the machines with this one chosen.</summary>
    public void OpenMachine(Pc pc)
    {
        ((MachinesPage)_pages[InterfacePageId.Machines]).ChooseMachine(pc);
        OpenPage(InterfacePageId.Machines);
    }

    public void OpenTokenizer(Tokenizer tokenizer)
    {
        ((TokenizerPage)_pages[InterfacePageId.Tokenizer]).ChooseTokenizer(tokenizer);
        OpenPage(InterfacePageId.Tokenizer);
    }

    public override void _Ready()
    {
        Size = new Vector2(1600, 900);
        ClipContents = true;
        Theme = UiStyle.CreateTheme();
        AddChild(new ColorRect { Color = UiStyle.Background, Size = Size, MouseFilter = MouseFilterEnum.Ignore });
        if (_game == null)
        {
            SetProcess(false);
            return;
        }

        BuildStatus();
        BuildDock();
        BuildStrip();
        AddPage(InterfacePageId.Training, new TrainingPage(this));
        AddPage(InterfacePageId.Machines, new MachinesPage(this));
        AddPage(InterfacePageId.Tokenizer, new TokenizerPage(this));
        AddPage(InterfacePageId.Models, new ModelsPage(this));
        AddPage(InterfacePageId.Market, new MarketPage(this));
        AddPage(InterfacePageId.Shop, new ShopPage(this));

        _flame = new StreakFlame { Position = TrainingFlamePosition, Size = new Vector2(160, 92), Visible = false };
        Ui.SetTip(_flame, "Your streak: good ratings in a row. It is only for your pride, the model does not learn faster from it.");
        AddChild(_flame);

        _messages = new MessageBox();
        AddChild(_messages);
        _tips = new TipBox();
        AddChild(_tips);
        _testCount = Game.State.Run?.TestHistory.Count ?? 0;
        OpenPage(InterfacePageId.Training);
    }

    public override void _Process(double delta)
    {
        _sinceRefresh += delta;
        if (_shownPlan != Plan.Changes)
        {
            _shownPlan = Plan.Changes;
            _isRefreshNeeded = true;
        }

        if (_isRefreshNeeded || _sinceRefresh >= RefreshSeconds)
        {
            _isRefreshNeeded = false;
            _sinceRefresh = 0;
            Refresh();
        }
    }

    private void Refresh()
    {
        if (Game.State.Run is { } run)
        {
            LastTests = run.Tests;
            if (run.TestHistory.Count > _testCount)
            {
                PlaySound("notification");
            }
        }

        _testCount = Game.State.Run?.TestHistory.Count ?? 0;
        if (_keptModelId is { } keptId && Game.State.FinishedModel?.Id != keptId)
        {
            _keptModelId = null;
            if (Game.State.Models.Find(model => model.Id == keptId) is { } kept)
            {
                OpenMarket(kept);
            }
        }

        foreach (Action update in _updates)
        {
            update();
        }

        _orders.Refresh();
        _pages[CurrentPage].Refresh();
        UpdateFlame();
    }

    private void UpdateFlame()
    {
        if (Game.State.Run is not { } run)
        {
            _flameRun = null;
            _flameTween?.Kill();
            _flame.Visible = false;
            return;
        }

        bool inCorner = CurrentPage != InterfacePageId.Training;
        if (!ReferenceEquals(run, _flameRun))
        {
            _flameRun = run;
            _flame.ShowAtOnce(run.Streak);
            PlaceFlame(inCorner, animate: false);
        }
        else
        {
            if (_flame.ShowStreak(run.Streak))
            {
                PlaySound("streak");
            }

            if (inCorner != _isFlameInCorner)
            {
                PlaceFlame(inCorner, animate: true);
            }
        }

        _flame.Visible = true;
    }

    private void PlaceFlame(bool inCorner, bool animate)
    {
        _isFlameInCorner = inCorner;
        _flame.MouseFilter = inCorner ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        Vector2 targetPosition = inCorner ? CornerFlamePosition : TrainingFlamePosition;
        Vector2 targetScale = inCorner ? CornerFlameScale : Vector2.One;
        float targetNumberAlpha = inCorner ? 0 : 1;

        _flameTween?.Kill();
        if (!animate)
        {
            _flame.Position = targetPosition;
            _flame.Scale = targetScale;
            _flame.NumberAlpha = targetNumberAlpha;
            return;
        }

        _flameTween = _flame.CreateTween().SetParallel();
        _flameTween.TweenProperty(_flame, "position", targetPosition, 0.28).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _flameTween.TweenProperty(_flame, "scale", targetScale, 0.28).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _flameTween.TweenMethod(Callable.From<float>(alpha => _flame.NumberAlpha = alpha), _flame.NumberAlpha, targetNumberAlpha, 0.18);
    }

    private void AddPage(InterfacePageId id, InterfacePage page)
    {
        page.Position = new Vector2(PageX, PageY);
        page.Visible = false;
        AddChild(page);
        _pages[id] = page;
    }

    private void BuildStatus()
    {
        Ui.AddText(this, "Money", 30, 12, 200, 15, UiStyle.SoftText);
        Label money = Ui.AddDisplay(this, "", 30, 30, 240, 28, UiStyle.Good);
        Label income = Ui.AddText(this, "", 0, 34, 200, 19, UiStyle.SoftText);
        _updates.Add(() =>
        {
            Ui.Show(money, NumberTexts.Money(Game.State.Money));
            double net = Game.Income - Game.ElectricityCost;
            Ui.Show(income, $"{(net >= 0 ? "+" : "")}{NumberTexts.Money(net)} /s");
            PlaceBehind(income, money);
        });

        Ui.AddTipText(this, "Best model", "The biggest model you have trained well. Bigger ones unlock new hardware, texts and places.", 374, 12, 15);
        Label size = Ui.AddDisplay(this, "", 374, 30, 240, 28);
        Label stage = Ui.AddText(this, "", 0, 34, 200, 19, UiStyle.SoftText);
        _updates.Add(() =>
        {
            double best = Game.State.BestParameters;
            Ui.Show(size, best > 0 ? NumberTexts.Parameters(best) : "none yet");
            Ui.Show(stage, best > 0 ? Speech.Stages[(int)Speech.GetStage(best) - 1].Name : "");
            PlaceBehind(stage, size);
        });

        AddMeter("Power", "All running PCs together. Above the limit the fuse trips.", 688, () => Game.State.IsFuseTripped ? "no power" : Ui.Watts(Game.UsedWatts),
            () => Game.UsedWatts / Game.FuseWatts, () => $"{Ui.Watts(Game.UsedWatts)} of {Ui.Watts(Game.FuseWatts)}. Above the limit the fuse trips.", () => Game.State.IsFuseTripped);
        AddMeter("Garage", "When the garage is too hot, the AI answers slower, at most by half.", 962, () => $"{Game.Temperature:0} °C",
            () => (Game.Temperature - 19) / 13, () => Game.HeatFactor < 1 ? $"Too hot: the AI only answers with {Ui.Percent(Game.HeatFactor)} speed. Get a better cooling." : "Cool enough. When it is too hot, the AI answers slower.", () => Game.HeatFactor < 1);
    }

    private void AddMeter(string name, string tip, float x, Func<string> getText, Func<double> getShare, Func<string> getTip, Func<bool> isBad)
    {
        TipLabel title = Ui.AddTipText(this, name, tip, x, 16, 15);
        Label value = Ui.AddText(this, "", x, 34, 110, 21, null, 600);
        UiBar bar = Ui.AddBar(this, x + 112, 44, 110);
        _updates.Add(() =>
        {
            Ui.SetTip(title, getTip());
            bool isWarning = isBad() || getShare() > 0.95;
            Ui.Show(value, getText(), isBad() ? UiStyle.Bad : UiStyle.Text);
            bar.Value = getShare();
            bar.SetColor(isWarning ? UiStyle.Bad : UiStyle.Accent);
        });
    }

    private static void PlaceBehind(Label label, Label number)
    {
        float width = UiStyle.DisplayFont.GetStringSize(number.Text, HorizontalAlignment.Left, -1, 28).X;
        float x = number.Position.X + width + 13;
        if (Mathf.Abs(label.Position.X - x) > 0.5f)
        {
            label.Position = new Vector2(x, label.Position.Y);
        }
    }

    private void BuildDock()
    {
        float y = PageY;
        foreach (InterfacePageId id in Enum.GetValues<InterfacePageId>())
        {
            UiButton button = Ui.AddButton(this, "", 16, y, 102, 82, () => OpenPage(id), ButtonLook.Dock, 15, radius: 14);
            var icon = new TextureRect
            {
                Texture = Pictures.GetIcon(id),
                Position = new Vector2(34, 12),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            button.AddChild(icon);
            icon.Size = new Vector2(34, 34);
            Label name = Ui.AddText(button, id.ToString(), 0, 50, 102, 15, null, 400, HorizontalAlignment.Center);
            UiDot badge = Ui.AddDot(button, 69, 9, 13, UiStyle.Gold);
            _badges[id] = badge;
            var arrows = new DockArrows { MouseFilter = MouseFilterEnum.Ignore };
            button.AddChild(arrows);
            _dockArrows[id] = arrows;
            y += 88;
            _updates.Add(() =>
            {
                bool isOpen = id == CurrentPage;
                button.SetSelected(isOpen);
                icon.Modulate = isOpen ? UiStyle.Accent : UiStyle.SoftText;
                Ui.Show(name, name.Text, isOpen ? UiStyle.Text : UiStyle.SoftText);
                badge.Visible = HasNews(id);
            });
        }
    }

    private bool HasNews(InterfacePageId id) => id switch
    {
        InterfacePageId.Tokenizer => Game.State.Tokenizers.All(tokenizer => tokenizer.Tokens.Count == 0),
        InterfacePageId.Training => Game.State.FinishedModel != null
            || (Game.State is { Run: null, Models.Count: 0 } && Game.State.Tokenizers.Any(tokenizer => tokenizer.Tokens.Count > 0)),
        _ => false,
    };

    private void BuildStrip()
    {
        Ui.AddText(this, "Next:", 30, 862, 60, 17, UiStyle.SoftText);
        Label goal = Ui.AddText(this, "", 76, 862, 760, 17, null, 600);
        _updates.Add(() =>
        {
            string text = Game.GetNextGoal();
            Ui.Show(goal, text.StartsWith("Next: ", StringComparison.Ordinal) ? text[6..] : text);
        });
        _orders = new Section(() => string.Join('|', Game.State.Orders.Take(3).Select(order => order.Name)) + Game.State.Orders.Count, BuildOrders);
        AddChild(_orders);
    }

    private void BuildOrders(Section section)
    {
        float right = 1570;
        int hidden = Game.State.Orders.Count - 3;
        if (hidden > 0)
        {
            Ui.AddText(section, $"and {hidden} more", right - 100, 862, 100, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            right -= 118;
        }

        foreach (Simulation.Hardware.Order order in Game.State.Orders.Take(3))
        {
            Label time = Ui.AddText(section, "", right - 46, 862, 46, 17, null, 600, HorizontalAlignment.Right);
            section.Track(() => Ui.Show(time, $"{Math.Ceiling(Math.Max(0, order.SecondsLeft))} s"));
            float width = Ui.Measure(order.Name, 17) + 4;
            Ui.AddText(section, order.Name, right - 46 - width, 862, width, 17, UiStyle.SoftText);
            right -= 46 + width + 20;
        }
    }
}
