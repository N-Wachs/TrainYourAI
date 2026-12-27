using Godot;
using TrainYourAI.Game.Garage;

namespace TrainYourAI.Game;

/// <summary>Everything on the display while walking: crosshair, hints, goal, messages, phone. Also the pause menu.</summary>
public partial class Hud : CanvasLayer
{
    private const float HintDistanceFromBottom = 90;

    private readonly Simulation.Game _game;
    private readonly GameSettings _settings;
    private Control _walking = null!;
    private Control _hint = null!;
    private HBoxContainer _hintRow = null!;
    private Control _goal = null!;
    private Label _goalText = null!;
    private Phone _phone = null!;
    private Toasts _toasts = null!;
    private ColorRect _fade = null!;
    private string _hintKey = "";
    private double _goalPause;

    public Hud(Simulation.Game game, GameSettings settings)
    {
        _game = game;
        _settings = settings;
    }

    public Hud() : this(null!, new GameSettings())
    {
    }

    public PausePanel Pause { get; private set; } = null!;

    public bool IsPhoneShown => _phone.IsShown;

    public string LastToast => _toasts.LastText;

    public override void _Ready()
    {
        Layer = 2;
        ProcessMode = ProcessModeEnum.Always;
        Theme theme = UiStyle.CreateTheme();
        BuildWalking(theme);

        _toasts = HudParts.WithSeparation(new Toasts { Theme = theme }, 10);
        _toasts.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _toasts.GrowHorizontal = Control.GrowDirection.Begin;
        _toasts.OffsetRight = -24;
        _toasts.OffsetLeft = -24;
        _toasts.OffsetTop = 24;
        AddChild(_toasts);

        _fade = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_fade);

        Pause = new PausePanel(_settings) { Theme = theme };
        AddChild(Pause);
    }

    public override void _Process(double delta)
    {
        // The garage appears out of the dark.
        if (_fade.Visible)
        {
            _fade.Color = new Color(0, 0, 0, Mathf.MoveToward(_fade.Color.A, 0, (float)delta * 1.6f));
            _fade.Visible = _fade.Color.A > 0;
        }

        if ((_goalPause -= delta) <= 0)
        {
            _goalPause = 0.25;
            _goalText.Text = _game.GetNextGoal();
            _goal.Visible = _settings.ShowsGoal && !_phone.IsShown;
        }
    }

    public void ShowWalking(bool isVisible)
    {
        _walking.Visible = isVisible;
        if (!isVisible)
        {
            _phone.IsShown = false;
        }
    }

    public void ShowPause(bool isVisible)
    {
        if (isVisible)
        {
            Pause.Open();
        }
        else
        {
            Pause.Visible = false;
        }
    }

    public void ShowPhone(bool isShown)
    {
        _phone.IsShown = isShown;
        _goalPause = 0;
    }

    /// <summary>Nothing lies over the monitor while the player sits there.</summary>
    public void ShowToasts(bool isVisible) => _toasts.Visible = isVisible;

    public void ShowToast(string title, string? text = null, Color? color = null) => _toasts.Show(title, text, color);

    /// <summary>What E and F would do with the object under the crosshair.</summary>
    public void ShowHint(IUsable? target)
    {
        string? useHint = target?.UseHint;
        string? secondHint = target?.SecondHint;
        string? info = useHint == null ? target?.Info : null;
        string key = $"{useHint}|{secondHint}|{info}";
        if (key == _hintKey)
        {
            return;
        }

        _hintKey = key;
        HudParts.Clear(_hintRow);
        if (info != null)
        {
            _hintRow.AddChild(HudParts.CreateText(info));
        }

        AddHint("E", useHint);
        AddHint("F", secondHint);
        _hint.Visible = _hintRow.GetChildCount() > 0;
    }

    private void AddHint(string key, string? text)
    {
        if (text != null)
        {
            _hintRow.AddChild(HudParts.CreateKeyHint(key, text));
        }
    }

    private void BuildWalking(Theme theme)
    {
        _walking = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        _walking.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_walking);

        CenterContainer center = HudParts.CreateCenter();
        _walking.AddChild(center);
        StyleBoxFlat dot = UiStyle.CreateBox(new Color(1, 1, 1, 0.9f), 3);
        dot.ShadowColor = new Color(0, 0, 0, 0.35f);
        dot.ShadowSize = 2;
        center.AddChild(HudParts.CreatePanel(dot, new Vector2(6, 6)));

        CenterContainer bottom = HudParts.CreateCenter();
        bottom.AnchorTop = 1;
        bottom.OffsetTop = -2 * HintDistanceFromBottom;
        _walking.AddChild(bottom);
        _hint = HudParts.CreatePanel(UiStyle.CreateBox(new Color(UiStyle.Background, 0.88f), 16, 14, 10), Vector2.Zero);
        _hint.Visible = false;
        bottom.AddChild(_hint);
        _hintRow = HudParts.WithSeparation(new HBoxContainer(), 26);
        _hint.AddChild(_hintRow);

        _goal = HudParts.CreateGlass(12, 16, 8, 0.66f);
        _goal.Position = new Vector2(24, 24);
        _goalText = HudParts.CreateText("", 17, 500);
        _goal.AddChild(_goalText);
        _walking.AddChild(_goal);

        _phone = new Phone(_game);
        _walking.AddChild(_phone);
    }
}
