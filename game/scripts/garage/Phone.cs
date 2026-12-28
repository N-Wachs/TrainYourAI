using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game.Garage;

/// <summary>The phone (Tab): money, parameters, deliveries, power and the next goal at a glance.</summary>
public partial class Phone : Control
{
    private static readonly Vector2 PhoneSize = new(330, 500);
    private const float Margin = 34;
    private const double MoveSeconds = 0.22;
    private const double RefreshSeconds = 0.2;

    private readonly Simulation.Game _game;
    private PanelContainer _body = null!;
    private Label _money = null!;
    private Label _income = null!;
    private Label _parameters = null!;
    private Label _model = null!;
    private Label _power = null!;
    private ProgressBar _powerBar = null!;
    private Label _temperature = null!;
    private Label _goal = null!;
    private VBoxContainer _orders = null!;
    private double _amount;
    private double _refreshPause;

    public Phone(Simulation.Game game)
    {
        _game = game;
    }

    public Phone() : this(null!)
    {
    }

    public bool IsShown { get; set; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        StyleBoxFlat frame = UiStyle.CreateBox(UiStyle.Background, 42, 20, 20);
        frame.SetBorderWidthAll(7);
        frame.BorderColor = new Color("05060a");
        frame.ShadowColor = new Color(0, 0, 0, 0.45f);
        frame.ShadowSize = 24;
        _body = HudParts.CreatePanel(frame, PhoneSize);
        AddChild(_body);
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 12);
        _body.AddChild(column);

        var notch = HudParts.CreatePanel(UiStyle.CreateBox(new Color("05060a"), 8), new Vector2(92, 16));
        notch.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        column.AddChild(notch);

        VBoxContainer money = AddTile(column, "Money");
        _money = HudParts.CreateText("", 32, 700);
        _income = HudParts.CreateText("", 16, 500, HudParts.Good);
        money.AddChild(_money);
        money.AddChild(_income);

        VBoxContainer model = AddTile(column, "Biggest model");
        _parameters = HudParts.CreateText("", 26, 700);
        _model = HudParts.CreateText("", 15, 400, UiStyle.SoftText);
        model.AddChild(_parameters);
        model.AddChild(_model);

        VBoxContainer power = AddTile(column, "Garage");
        _power = HudParts.CreateText("", 16, 500);
        _powerBar = CreateBar();
        _temperature = HudParts.CreateText("", 15, 400, UiStyle.SoftText);
        power.AddChild(_power);
        power.AddChild(_powerBar);
        power.AddChild(_temperature);

        _orders = AddTile(column, "Deliveries");

        VBoxContainer goal = AddTile(column, "Next");
        _goal = HudParts.CreateText("", 16, 500);
        _goal.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        goal.AddChild(_goal);
        Refresh();
        Visible = false;
    }

    public override void _Process(double delta)
    {
        _amount = Mathf.MoveToward(_amount, IsShown ? 1 : 0, delta / MoveSeconds);
        Visible = _amount > 0;
        if (!Visible)
        {
            return;
        }

        float eased = Mathf.SmoothStep(0f, 1f, (float)_amount);
        _body.Position = new Vector2(
            Size.X - _body.Size.X - Margin,
            Mathf.Lerp(Size.Y + 30, Size.Y - _body.Size.Y - Margin, eased));
        if ((_refreshPause -= delta) <= 0)
        {
            _refreshPause = RefreshSeconds;
            Refresh();
        }
    }

    private void Refresh()
    {
        _money.Text = NumberTexts.Money(_game.State.Money);
        double income = _game.Income - _game.ElectricityCost;
        _income.Text = $"{(income >= 0 ? "+" : "")}{NumberTexts.Money(income)} per second";
        _income.AddThemeColorOverride("font_color", income > 0 ? HudParts.Good : income < 0 ? HudParts.Bad : UiStyle.SoftText);
        var biggest = _game.State.Models.MaxBy(model => model.Parameters);
        _parameters.Text = biggest == null ? "None yet" : NumberTexts.Parameters(biggest.Parameters);
        _model.Text = _game.State.Run is { } run ? $"In training: {NumberTexts.Parameters(run.Parameters)}" : biggest?.Name ?? "Train one on the PC";
        double share = _game.UsedWatts / _game.FuseWatts;
        _power.Text = _game.State.IsFuseTripped ? "The fuse has tripped" : FormattableString.Invariant($"{_game.UsedWatts:N0} of {_game.FuseWatts:N0} W");
        _powerBar.Value = share;
        _powerBar.AddThemeStyleboxOverride("fill", UiStyle.CreateBox(share > 0.9 ? HudParts.Warning : UiStyle.Accent, 4));
        _temperature.Text = $"{_game.Temperature:0} °C{(_game.HeatFactor < 0.99 ? $", too hot: {_game.HeatFactor * 100:0} % speed" : "")}";
        _goal.Text = _game.GetNextGoal().Replace("Next: ", "");
        _goal.Text = _goal.Text[..1].ToUpperInvariant() + _goal.Text[1..];
        RefreshOrders();
        // The wrapped goal first asks for many lines, the phone would stay that long.
        _body.ResetSize();
    }

    private void RefreshOrders()
    {
        while (_orders.GetChildCount() > 1)
        {
            Node last = _orders.GetChild(-1);
            _orders.RemoveChild(last);
            last.QueueFree();
        }

        if (_game.State.Package.Count > 0)
        {
            _orders.AddChild(HudParts.CreateText("Package at the garage door", 16, 500, HudParts.Good));
        }

        foreach (Order order in _game.State.Orders.OrderBy(order => order.SecondsLeft).Take(3))
        {
            Label name = HudParts.CreateText(order.Name, 16, 500);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            HBoxContainer row = HudParts.WithSeparation(new HBoxContainer(), 8);
            row.AddChild(name);
            row.AddChild(HudParts.CreateText($"{Math.Ceiling(Math.Max(0, order.SecondsLeft)):0} s", 16, 600, UiStyle.SoftText));
            _orders.AddChild(row);
            ProgressBar bar = CreateBar();
            bar.Value = 1 - order.SecondsLeft / Math.Max(1, order.SecondsTotal);
            _orders.AddChild(bar);
        }

        if (_game.State.Orders.Count > 3)
        {
            _orders.AddChild(HudParts.CreateText($"and {_game.State.Orders.Count - 3} more", 15, 400, UiStyle.SoftText));
        }
        else if (_game.State.Orders.Count == 0 && _game.State.Package.Count == 0)
        {
            _orders.AddChild(HudParts.CreateText("Nothing on its way", 16, 400, UiStyle.SoftText));
        }
    }

    private static VBoxContainer AddTile(VBoxContainer parent, string title)
    {
        PanelContainer tile = HudParts.CreatePanel(UiStyle.CreateBox(UiStyle.Face, 16, 16, 11));
        parent.AddChild(tile);
        VBoxContainer column = HudParts.WithSeparation(new VBoxContainer(), 3);
        tile.AddChild(column);
        column.AddChild(HudParts.CreateText(title, 14, 400, UiStyle.SoftText));
        return column;
    }

    private static ProgressBar CreateBar()
    {
        var bar = new ProgressBar { MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 7), MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeStyleboxOverride("background", UiStyle.CreateBox(UiStyle.Line, 4));
        bar.AddThemeStyleboxOverride("fill", UiStyle.CreateBox(UiStyle.Accent, 4));
        return bar;
    }
}
