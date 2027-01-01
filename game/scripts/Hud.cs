using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Game.Online;
using TrainYourAI.Game.Updates;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game;

/// <summary>Everything on the display while walking: crosshair, line of a machine, hints, goal, messages, phone. Also the pause menu.</summary>
public partial class Hud : CanvasLayer
{
    private const float HintDistanceFromBottom = 62;
    private const int LineSize = 19;
    private const double HintSeconds = 0.1;
    private const float FadeSpeed = 1.6f;

    /// <summary>After loading a room the first pictures take long, they must not swallow the way out of the dark.</summary>
    private const double LongestFadeStep = 1 / 30.0;

    private readonly Simulation.Game _game;
    private readonly GameSettings _settings;
    private readonly UpdateLog? _updateLog;
    private readonly OnlineMode _mode;
    private readonly string _lobbyName;
    private Control _walking = null!;
    private Control _line = null!;
    private RichTextLabel _lineText = null!;
    private Control _hint = null!;
    private HBoxContainer _hintRow = null!;
    private Control _goal = null!;
    private Label _goalText = null!;
    private Phone _phone = null!;
    private Toasts _toasts = null!;
    private ColorRect _fade = null!;
    private string _hintKey = "";
    private string _lineKey = "";
    private IUsable? _target;
    private double _hintPause;
    private double _goalPause;
    private double _darkSeconds;
    private Action? _whenDark;

    public Hud(Simulation.Game game, GameSettings settings, UpdateLog? updateLog, OnlineMode mode = OnlineMode.Solo, string lobbyName = "")
    {
        _mode = mode;
        _lobbyName = lobbyName;
        _game = game;
        _settings = settings;
        _updateLog = updateLog;
    }

    public Hud() : this(null!, new GameSettings(), null)
    {
    }

    public PausePanel Pause { get; private set; } = null!;

    public UpdateWindow Updates { get; private set; } = null!;

    public OnlineWindow Online { get; private set; } = null!;

    /// <summary>Names of the other players in the room.</summary>
    public PlayerTags Tags { get; private set; } = null!;

    public bool IsPhoneShown => _phone.IsShown;

    public string LastToast => _toasts.LastText;

    public override void _Ready()
    {
        Layer = 2;
        ProcessMode = ProcessModeEnum.Always;
        Theme theme = UiStyle.CreateTheme();
        Tags = new PlayerTags { Theme = theme };
        AddChild(Tags);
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

        Pause = new PausePanel(_settings, _updateLog, _mode, _lobbyName) { Theme = theme };
        AddChild(Pause);

        Online = new OnlineWindow { Theme = theme };
        AddChild(Online);

        Updates = new UpdateWindow { Theme = theme };
        AddChild(Updates);
    }

    public override void _Process(double delta)
    {
        StepFade(Math.Min(delta, LongestFadeStep));

        if ((_goalPause -= delta) <= 0)
        {
            _goalPause = 0.25;
            _goalText.Text = _game.GetNextGoal();
            _goal.Visible = _settings.ShowsGoal && !_phone.IsShown;
        }
    }

    /// <summary>The picture gets dark, then something happens that nobody should see, then the garage appears again.</summary>
    public void FadeOut(Action whenDark)
    {
        _whenDark = whenDark;
        _fade.Visible = true;
    }

    /// <param name="seconds">So long it stays dark.</param>
    public void StayDark(double seconds) => _darkSeconds = seconds;

    public void ShowWalking(bool isVisible)
    {
        _walking.Visible = isVisible;
        Tags.IsOwnVisible = isVisible;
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
            Online.Close();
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

    /// <summary>What a machine under the crosshair does, and what E and F would do with the object.</summary>
    public void ShowHint(IUsable? target, double delta)
    {
        if (target == _target && (_hintPause -= delta) > 0)
        {
            return;
        }

        _target = target;
        _hintPause = HintSeconds;
        ShowLine(MachineView.Find(target));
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

    /// <summary>"PC 2 - VRAM 6 GB, RAM 4 GB - RSI: General 4" with coloured states. All words come from MachineTexts.</summary>
    private void ShowLine(MachineView? machine)
    {
        string line = machine == null ? "" : MachineTexts.GetLine(_game, machine.Pc);
        _line.Visible = machine != null;
        if (line == _lineKey || machine == null)
        {
            return;
        }

        _lineKey = line;
        string name = _game.GetMachineName(machine.Pc);
        string state = MachineTexts.GetState(_game, machine.Pc);
        string[] middle = line[name.Length..^state.Length].Split(" - ");
        _lineText.Clear();
        _lineText.PushFont(UiStyle.CreateFont(600), LineSize);
        _lineText.AddText(name);
        _lineText.Pop();
        for (int index = 0; index < middle.Length; index++)
        {
            if (index > 0)
            {
                AddColored(" - ", UiStyle.SoftText);
            }

            _lineText.AddText(middle[index]);
        }

        AddState(state, machine.Pc.IsComplete);
    }

    /// <summary>The first or the last words of the state get a colour if they say that the machine does not work.</summary>
    private void AddState(string state, bool isComplete)
    {
        int pause = state.IndexOf("paused, ", StringComparison.Ordinal);
        int comma = state.IndexOf(',');
        if (!isComplete)
        {
            _lineText.AddText(state);
        }
        else if (state == "Free")
        {
            AddColored(state, HudParts.Good);
        }
        else if (pause > 0)
        {
            _lineText.AddText(state[..pause]);
            AddColored(state[pause..], HudParts.Warning);
        }
        else if (state.StartsWith("Switched off", StringComparison.Ordinal) || state.StartsWith("No power", StringComparison.Ordinal))
        {
            AddColored(comma < 0 ? state : state[..comma], HudParts.Bad);
            _lineText.AddText(comma < 0 ? "" : state[comma..]);
        }
        else
        {
            _lineText.AddText(state);
        }
    }

    private void AddColored(string text, Color color)
    {
        _lineText.PushColor(color);
        _lineText.AddText(text);
        _lineText.Pop();
    }

    private void StepFade(double delta)
    {
        if (!_fade.Visible)
        {
            return;
        }

        if (_whenDark == null && (_darkSeconds -= delta) > 0)
        {
            return;
        }

        float target = _whenDark != null ? 1 : 0;
        _fade.Color = new Color(0, 0, 0, Mathf.MoveToward(_fade.Color.A, target, (float)delta * FadeSpeed * (target + 1)));
        _fade.Visible = _fade.Color.A > 0 || _whenDark != null;
        if (_fade.Color.A >= 1 && _whenDark is { } action)
        {
            _whenDark = null;
            action();
        }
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

        VBoxContainer bottom = HudParts.WithSeparation(new VBoxContainer(), 8);
        bottom.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        bottom.GrowVertical = Control.GrowDirection.Begin;
        bottom.OffsetBottom = -HintDistanceFromBottom;
        bottom.OffsetTop = -HintDistanceFromBottom;
        _walking.AddChild(bottom);
        _line = HudParts.CreateGlass(12, 18, 7);
        _line.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _line.Visible = false;
        bottom.AddChild(_line);
        _lineText = new RichTextLabel
        {
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _lineText.AddThemeFontOverride("normal_font", UiStyle.CreateFont(400));
        _lineText.AddThemeFontSizeOverride("normal_font_size", LineSize);
        _lineText.AddThemeColorOverride("default_color", UiStyle.Text);
        _line.AddChild(_lineText);

        _hint = HudParts.CreateGlass(16, 14, 10);
        _hint.CustomMinimumSize = new Vector2(0, 54);
        _hint.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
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
