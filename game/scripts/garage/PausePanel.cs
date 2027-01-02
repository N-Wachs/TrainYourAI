using Godot;
using TrainYourAI.Game.Online;
using TrainYourAI.Game.Updates;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game.Garage;

/// <summary>The pause menu with its settings. In a lobby it is only a menu, the game continues behind it.</summary>
public partial class PausePanel : ColorRect
{
    private readonly GameSettings _settings;
    private readonly UpdateLog? _updateLog;
    private readonly OnlineMode _mode;
    private readonly string _lobbyName;
    private readonly List<Control> _pages = [];
    private Control _menu = null!;
    private Control _settingsPage = null!;
    private Control _newGamePage = null!;
    private Control _newsPage = null!;
    private bool _isDragging;
    private bool _hasUnsavedSettings;

    /// <param name="lobbyName">Only used in a lobby.</param>
    public PausePanel(GameSettings settings, UpdateLog? updateLog, OnlineMode mode = OnlineMode.Solo, string lobbyName = "")
    {
        _settings = settings;
        _updateLog = updateLog;
        _mode = mode;
        _lobbyName = lobbyName;
    }

    public PausePanel() : this(new GameSettings(), null)
    {
    }

    public event Action? ContinuePressed;

    public event Action? NewGamePressed;

    public event Action? QuitPressed;

    public event Action? MultiplayerPressed;

    public event Action? PlayersPressed;

    public event Action? SaveFolderPressed;

    /// <summary>"Close lobby" or "Leave lobby".</summary>
    public event Action? LeavePressed;

    /// <summary>Has to be visible at once. A dragged slider sends this many times per second.</summary>
    public event Action? SettingsChanged;

    /// <summary>The player has finished a change, so the file can be written.</summary>
    public event Action? SettingsDecided;

    public override void _Ready()
    {
        Color = HudParts.Shade;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        bool isSolo = _mode == OnlineMode.Solo;
        _menu = CreatePage(isSolo ? "Paused" : _lobbyName, 400, column =>
        {
            if (!isSolo)
            {
                column.AddChild(HudParts.CreateText("The game continues.", 18, 400, UiStyle.SoftText));
            }

            column.AddChild(HudParts.CreateButton("Continue", () => ContinuePressed?.Invoke(), true));
            column.AddChild(isSolo
                ? HudParts.CreateButton("Multiplayer", () => MultiplayerPressed?.Invoke())
                : HudParts.CreateButton("Players", () => PlayersPressed?.Invoke()));
            column.AddChild(HudParts.CreateButton("Settings", () => ShowPage(_settingsPage)));
            column.AddChild(HudParts.CreateButton("What's new", () => ShowPage(_newsPage)));
            column.AddChild(isSolo
                ? HudParts.CreateButton("New game", () => ShowPage(_newGamePage))
                : HudParts.CreateButton(_mode == OnlineMode.Host ? "Close lobby" : "Leave lobby", () => LeavePressed?.Invoke()));
            column.AddChild(HudParts.CreateButton(_mode == OnlineMode.Guest ? "Quit" : "Save and quit", () => QuitPressed?.Invoke()));
        });
        _settingsPage = CreatePage("Settings", 640, BuildSettings);
        _newsPage = CreatePage("What's new", UpdateLogView.WindowWidth, BuildNews);
        _newGamePage = CreatePage("Start a new game?", 460, column =>
        {
            Label text = HudParts.CreateText("Your garage, your models and your money will be gone. This cannot be undone.", 18, 400, UiStyle.SoftText);
            text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            text.CustomMinimumSize = new Vector2(380, 0);
            column.AddChild(text);
            column.AddChild(HudParts.CreateButton("Keep playing", () => ShowPage(_menu), true));
            column.AddChild(HudParts.CreateButton("Start new game", () => NewGamePressed?.Invoke()));
        });
    }

    /// <summary>A slider that is still held says nothing when the menu closes or the game ends, its value has to be saved anyway.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationExitTree || (what == NotificationVisibilityChanged && !IsVisibleInTree()))
        {
            DecideSettings();
        }
    }

    public void Open()
    {
        Visible = true;
        ShowPage(_menu);
    }

    public void OpenSettings()
    {
        Visible = true;
        ShowPage(_settingsPage);
    }

    /// <summary>One page back. False if the menu itself is shown.</summary>
    public bool GoBack()
    {
        if (_menu.Visible)
        {
            return false;
        }

        ShowPage(_menu);
        return true;
    }

    /// <summary>For the self test: middle of a button with this text.</summary>
    public Vector2? FindButton(string text)
    {
        return FindChildren("*", "Button", true, false).OfType<Button>()
            .FirstOrDefault(button => button.IsVisibleInTree() && button.Text == text)?.GetGlobalRect().GetCenter();
    }

    private void ShowPage(Control page)
    {
        DecideSettings();
        foreach (Control other in _pages)
        {
            other.Visible = other == page;
        }
    }

    private Control CreatePage(string title, float width, Action<VBoxContainer> build)
    {
        CenterContainer center = HudParts.CreateWindow(title, width, out VBoxContainer column);
        AddChild(center);
        _pages.Add(center);
        build(column);
        return center;
    }

    private void BuildNews(VBoxContainer column)
    {
        if (_updateLog != null)
        {
            column.AddChild(HudParts.CreateText($"You have version {_updateLog.Current}", 18, 400, UiStyle.SoftText));
            column.AddChild(new UpdateLogView(_updateLog.Entries));
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        column.AddChild(HudParts.CreateButton("Back", () => ShowPage(_menu), true));
    }

    private void BuildSettings(VBoxContainer column)
    {
        AddSlider(column, "Volume", 0, 1, 0.05, _settings.Volume, value => _settings.Volume = value, ToPercent);
        AddSlider(column, "Music", 0, 1, 0.05, _settings.MusicVolume, value => _settings.MusicVolume = value, ToPercent);
        AddSlider(column, "Mouse speed", 0.2, 3, 0.1, _settings.MouseSpeed, value => _settings.MouseSpeed = value, ToPercent);
        AddSlider(column, "Field of view", 60, 100, 1, _settings.FieldOfView, value => _settings.FieldOfView = value, value => $"{value:0}°");
        AddSlider(column, "3D resolution", 0.5, 1, 0.05, _settings.ResolutionScale, value => _settings.ResolutionScale = value, ToPercent);
        AddSwitch(column, "Full screen", _settings.IsFullScreen, value => _settings.IsFullScreen = value);
        AddSwitch(column, "Vertical sync", _settings.HasVsync, value => _settings.HasVsync = value);
        AddSwitch(column, "Head movement while walking", _settings.HasHeadMovement, value => _settings.HasHeadMovement = value);
        AddSwitch(column, "Show the next goal", _settings.ShowsGoal, value => _settings.ShowsGoal = value);
        AddSaveFolder(column);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        column.AddChild(HudParts.CreateButton("Back", () => ShowPage(_menu), true));
    }

    private void ChangeSettings()
    {
        _hasUnsavedSettings = true;
        SettingsChanged?.Invoke();
        if (!_isDragging)
        {
            DecideSettings();
        }
    }

    private void DecideSettings()
    {
        _isDragging = false;
        if (_hasUnsavedSettings)
        {
            _hasUnsavedSettings = false;
            SettingsDecided?.Invoke();
        }
    }

    private void AddSaveFolder(VBoxContainer column)
    {
        HBoxContainer row = AddRow(column, "Save folder");
        bool isSolo = _mode == OnlineMode.Solo;
        string folder = _settings.SaveFolder == "" ? "Standard" : _settings.SaveFolder;
        Label text = HudParts.CreateText(isSolo ? folder : "Only outside of a lobby", 16, 400, UiStyle.SoftText);
        text.CustomMinimumSize = new Vector2(270, 0);
        text.HorizontalAlignment = HorizontalAlignment.Right;
        text.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        row.AddChild(text);
        if (isSolo)
        {
            Button button = HudParts.CreateButton("Change", () => SaveFolderPressed?.Invoke());
            button.CustomMinimumSize = new Vector2(84, 34);
            foreach (string state in new[] { "normal", "hover", "pressed" })
            {
                button.AddThemeStyleboxOverride(state, UiStyle.CreateBox(state == "hover" ? UiStyle.RaisedHover : UiStyle.Raised, 10, 12, 3));
            }

            row.AddChild(button);
        }
    }

    private static string ToPercent(double value) => $"{value * 100:0} %";

    private HBoxContainer AddRow(VBoxContainer column, string text)
    {
        HBoxContainer row = HudParts.WithSeparation(new HBoxContainer { CustomMinimumSize = new Vector2(0, 34) }, 16);
        Label label = HudParts.CreateText(text, 18);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(label);
        column.AddChild(row);
        return row;
    }

    private void AddSlider(VBoxContainer column, string text, double low, double high, double step, double value, Action<double> changed, Func<double, string> toText)
    {
        HBoxContainer row = AddRow(column, text);
        var slider = new HSlider
        {
            MinValue = low,
            MaxValue = high,
            Step = step,
            Value = value,
            CustomMinimumSize = new Vector2(250, 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            FocusMode = FocusModeEnum.None,
        };
        slider.AddThemeStyleboxOverride("slider", UiStyle.CreateBox(UiStyle.Line, 4, 0, 4));
        slider.AddThemeStyleboxOverride("grabber_area", UiStyle.CreateBox(UiStyle.Accent, 4, 0, 4));
        slider.AddThemeStyleboxOverride("grabber_area_highlight", UiStyle.CreateBox(UiStyle.AccentHover, 4, 0, 4));
        row.AddChild(slider);
        Label number = HudParts.CreateText(toText(value), 18, 600);
        number.CustomMinimumSize = new Vector2(64, 0);
        number.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(number);
        slider.ValueChanged += newValue =>
        {
            changed(newValue);
            number.Text = toText(newValue);
            ChangeSettings();
        };

        // A click on the track is also a short drag, the mouse wheel is none.
        slider.DragStarted += () => _isDragging = true;
        slider.DragEnded += _ => DecideSettings();
    }

    private void AddSwitch(VBoxContainer column, string text, bool value, Action<bool> changed)
    {
        HBoxContainer row = AddRow(column, text);
        var button = new Button { CustomMinimumSize = new Vector2(84, 34), FocusMode = FocusModeEnum.None };
        row.AddChild(button);
        ShowValue();
        button.Pressed += () =>
        {
            value = !value;
            changed(value);
            ShowValue();
            ChangeSettings();
        };

        void ShowValue()
        {
            button.Text = value ? "On" : "Off";
            button.ThemeTypeVariation = value ? "MainButton" : "";
            foreach (string state in new[] { "normal", "hover", "pressed" })
            {
                Color color = value ? state == "hover" ? UiStyle.AccentHover : UiStyle.Accent : state == "hover" ? UiStyle.RaisedHover : UiStyle.Raised;
                button.AddThemeStyleboxOverride(state, UiStyle.CreateBox(color, 10, 12, 3));
            }
        }
    }
}
