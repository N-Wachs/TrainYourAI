using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>
/// Builds the garage, runs the simulation and switches between walking, sitting at the monitor,
/// working on an open PC and the pause menu.
/// </summary>
public partial class GarageGame : Node3D
{
    private const double SaveSeconds = 30;
    private const double ConfirmSeconds = 3;
    private const double LongestStep = 0.25;
    private const float HatchDegrees = 85;

    private readonly List<PcView> _pcViews = [];
    private SaveStore _store = null!;
    private GameSettings _settings = null!;
    private GarageRoom _room = null!;
    private GarageMood _mood = null!;
    private ComputerStation _station = null!;
    private Hud _hud = null!;
    private double _sinceSave;
    private double _confirmLeft;
    private double _inventoryPause;
    private int _tokenCombo;
    private bool _savesSoon;
    private bool _isSelfTest;

    public Simulation.Game Game { get; private set; } = null!;

    public Player Player { get; private set; } = null!;

    public MonitorView MonitorView { get; private set; } = null!;

    public InstallView InstallView { get; private set; } = null!;

    public PackageBox Package { get; private set; } = null!;

    public PcInterface Interface { get; private set; } = null!;

    public Hud Hud => _hud;

    public LedBoard Board => _mood.Board;

    public SaveStore Store => _store;

    public GameSettings Settings => _settings;

    public IReadOnlyList<PcView> PcViews => _pcViews;

    public bool IsPaused { get; private set; }

    public override void _Ready()
    {
        // Esc has to work while the rest of the game is paused.
        ProcessMode = ProcessModeEnum.Always;
        InputActions.Register();
        _isSelfTest = OS.GetCmdlineUserArgs().Contains("selftest");
        MouseCapture.IsAllowed = !_isSelfTest;

        // Self tests have their own folder and never touch the real save game.
        string folder = _isSelfTest ? "user://selftest/" : "user://";
        _store = new SaveStore(folder);
        if (_isSelfTest)
        {
            _store.Delete();
        }

        Game = _store.LoadOrCreate(SaveStore.LoadData());
        _settings = _isSelfTest ? new GameSettings() : GameSettings.Load(folder + "settings.json");
        GetTree().AutoAcceptQuit = false;

        // Sharper shadows inside the open PCs.
        GetViewport().PositionalShadowAtlasSize = 4096;
        BuildGarage();
        BuildViews();
        _settings.Apply(GetViewport(), Player, !_isSelfTest);
        MouseCapture.Set(true);
        if (_store.Problem != null)
        {
            _hud.ShowToast(_store.Problem, null, HudParts.Warning);
        }

        if (_isSelfTest)
        {
            AddChild(new SelfTest(this));
        }
    }

    public override void _Process(double delta)
    {
        if (!IsPaused)
        {
            Game.Step(Math.Min(delta, LongestStep));
            HandleEvents();
            ShowState(delta);
            StepSaving(delta);
        }

        IUsable? target = Player.HasControl ? Player.Target : null;
        _hud.ShowHint(target);
    }

    // Before the interface gets the event, otherwise every panel below the mouse would swallow the right click.
    public override void _Input(InputEvent inputEvent)
    {
        if (inputEvent.IsActionPressed(InputActions.Phone) && !IsPaused && Player.HasControl)
        {
            _hud.ShowPhone(!_hud.IsPhoneShown);
            GarageSounds.Play("hover");
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!inputEvent.IsActionPressed(InputActions.Back))
        {
            return;
        }

        if (IsPaused)
        {
            if (!_hud.Pause.GoBack() && inputEvent is InputEventKey)
            {
                SetPaused(false);
            }

            GetViewport().SetInputAsHandled();
        }
        else if (MonitorView.IsActive)
        {
            MonitorView.Leave();
            GetViewport().SetInputAsHandled();
        }
        else if (InstallView.IsActive)
        {
            InstallView.Leave();
            GetViewport().SetInputAsHandled();
        }
        else if (_hud.IsPhoneShown)
        {
            _hud.ShowPhone(false);
            GetViewport().SetInputAsHandled();
        }
        else if (inputEvent is InputEventKey)
        {
            SetPaused(true);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            Quit();
        }
    }

    public bool Save()
    {
        _sinceSave = 0;
        _savesSoon = false;
        return _store.Save(Game);
    }

    // ---------- building ----------

    private void BuildGarage()
    {
        AddChild(new Sound());
        _room = new GarageRoom();
        AddPausable(_room);

        Interface = new PcInterface(Game);
        Interface.SoundRequested += PlayInterfaceSound;
        _station = new ComputerStation(Interface) { Transform = GarageRoom.MonitorPlace, HasPicture = false };
        _station.Used += SitDown;
        AddPausable(_station);

        Player = new Player { Position = GaragePlaces.PlayerStart };
        Player.Stepped += GarageSounds.PlayStep;
        AddPausable(Player);
        Player.LookAtPoint(new Vector3(0.38f, 1.0f, -3));

        Package = new PackageBox(Game, Player);
        Package.Unpacked += Unpack;
        Package.HatchMoved += share => _room.HatchFlap.Rotation = new Vector3(share * Mathf.DegToRad(HatchDegrees), 0, 0);
        AddPausable(Package);

        var fuseBox = new FuseBox(Game);
        fuseBox.Flipped += FlipFuse;
        AddPausable(fuseBox);

        _mood = new GarageMood(Game, _room);
        AddPausable(_mood);
        _mood.Board.MilestoneReached += _ => GarageSounds.Play("milestone");
    }

    private void BuildViews()
    {
        MonitorView = new MonitorView();
        MonitorView.Left += StandUp;
        AddPausable(MonitorView);

        InstallView = new InstallView(Game);
        InstallView.Left += LeavePc;
        InstallView.Changed += () => _savesSoon = true;
        AddPausable(InstallView);

        _hud = new Hud(Game, _settings);
        AddChild(_hud);
        _hud.Pause.ContinuePressed += () => SetPaused(false);
        _hud.Pause.QuitPressed += Quit;
        _hud.Pause.NewGamePressed += StartNewGame;
        _hud.Pause.SettingsChanged += () =>
        {
            _settings.Apply(GetViewport(), Player, !_isSelfTest);
            if (!_isSelfTest)
            {
                _settings.Save();
            }
        };
    }

    private void AddPausable(Node node)
    {
        node.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(node);
    }

    // ---------- state to garage ----------

    private void ShowState(double delta)
    {
        while (_pcViews.Count < Game.State.Pcs.Count)
        {
            var view = new PcView(Game, Game.State.Pcs[_pcViews.Count], _pcViews.Count);
            view.OpenRequested += RequestOpen;
            view.PowerRequested += SwitchPower;
            _pcViews.Add(view);
            AddPausable(view);
            _room.RefreshReflections();
        }

        if (_confirmLeft > 0 && (_confirmLeft -= delta) <= 0)
        {
            foreach (PcView view in _pcViews)
            {
                view.IsOpeningConfirmed = false;
            }
        }

        // The interface can sell parts, and a delivery changes the cards of an open PC.
        if ((_inventoryPause -= delta) <= 0)
        {
            _inventoryPause = 0.5;
            foreach (PcView view in _pcViews)
            {
                view.Sync(false);
            }
        }

        IReadOnlyList<Pc> running = Game.RunningPcs;
        IReadOnlyList<Pc> training = Game.TrainingPcs(Game.State.Run);
        bool isWorking = Game.State.Run is { } run && (run.IsTesting || run.Task is { IsWritten: false } || run.HelperModelId != null);
        float heat = (float)Math.Clamp((1 - Game.HeatFactor) * 2, 0, 1);
        foreach (PcView view in _pcViews)
        {
            bool isHelper = Game.State.Run?.HelperPc == view.Index;
            view.ShowText(!running.Contains(view.Pc) ? "" : isHelper ? "RSI"
                : Game.State.Run is { } current ? NumberTexts.Parameters(current.Parameters) : "READY");
            view.Step(delta, running.Contains(view.Pc), isWorking && (training.Contains(view.Pc) || isHelper), heat);
        }

        _mood.Step(delta);
        Player.HasLight = Game.State.IsFuseTripped;
        _station.HasPicture = running.Count > 0;
        _station.NoPictureHint = Game.State.IsFuseTripped ? "No power, look at the fuse box" : "No picture, switch on a PC first";
        if (running.Count == 0 && MonitorView.IsActive)
        {
            MonitorView.Leave();
        }
    }

    private void HandleEvents()
    {
        var arrived = new List<string>();
        while (Game.TakeEvent() is { } gameEvent)
        {
            if (gameEvent.Type == GameEventType.PackageArrived)
            {
                arrived.Add(gameEvent.Text);
            }
            else
            {
                HandleEvent(gameEvent);
            }
        }

        if (arrived.Count > 0)
        {
            Package.Arrive();
            Tell("Package at the garage door", string.Join(", ", arrived), HudParts.Good);
        }
    }

    private void HandleEvent(GameEvent gameEvent)
    {
        switch (gameEvent.Type)
        {
            case GameEventType.DownloadFinished:
                GarageSounds.Play("download_done");
                Tell("Download finished", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.UpgradeInstalled:
                GarageSounds.Play("part_snap");
                Tell("Installed in the garage", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.FuseTripped:
                TripFuse();
                break;
            case GameEventType.TrainingFinished:
                GarageSounds.Play("training_done");
                Tell("Training finished", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.Released:
                _savesSoon = true;
                break;
            case GameEventType.TrendStarted:
                GarageSounds.Play("trend");
                Tell("Trend", $"{gameEvent.Text} models earn twice as much for a while", HudParts.Warning);
                break;
            case GameEventType.NewStage:
                GarageSounds.Play("new_stage");
                _mood.Celebrate();
                Tell("Your AI reached a new stage", gameEvent.Text, UiStyle.Accent);
                _savesSoon = true;
                break;
            case GameEventType.Purchase:
                _savesSoon = true;
                break;
        }
    }

    /// <summary>On the monitor while sitting there, otherwise at the edge of the display.</summary>
    private void Tell(string title, string text, Color? color = null)
    {
        if (MonitorView.IsActive)
        {
            Interface.ShowMessage(title, text);
        }
        else
        {
            _hud.ShowToast(title, text, color);
        }
    }

    /// <summary>Every token found in a row sounds half a tone higher.</summary>
    private void PlayInterfaceSound(string name)
    {
        _tokenCombo = name == "token_hit" ? Math.Min(_tokenCombo + 1, 12) : name is "token_wrong" or "token_done" ? 0 : _tokenCombo;
        GarageSounds.Play(name, null, name == "token_hit" ? Mathf.Pow(2, (_tokenCombo - 1) / 12f) : 1);
    }

    private void StepSaving(double delta)
    {
        _sinceSave += delta;
        if (_savesSoon || _sinceSave >= SaveSeconds)
        {
            Save();
        }
    }

    // ---------- power ----------

    private void SwitchPower(PcView view)
    {
        Pc pc = view.Pc;
        if (pc.IsOn)
        {
            Game.SwitchPc(pc, false);
            GarageSounds.Play("power_off", view);
            _savesSoon = true;
            return;
        }

        if (Game.GetPowerProblem(pc) is { } problem)
        {
            GarageSounds.Play("denied", view);
            _hud.ShowToast($"{view.Title} stays off", problem, HudParts.Warning);
            return;
        }

        Game.SwitchPc(pc, true);
        GarageSounds.Play("power_on", view);
        _savesSoon = true;
    }

    private void TripFuse()
    {
        Sound.Instance?.PlayAt("fuse_trip", GaragePlaces.FuseBox);
        GarageSounds.Play("power_off");
        _hud.ShowToast("The fuse has tripped", "Flip the switch at the fuse box beside the garage door", HudParts.Bad);
        _savesSoon = true;
    }

    private void FlipFuse()
    {
        bool[] wasOn = [.. Game.State.Pcs.Select(pc => pc.IsOn)];
        Game.ResetFuse();
        Sound.Instance?.PlayAt("fuse_switch", GaragePlaces.FuseBox);
        string[] stayedOff = [.. _pcViews.Where(view => wasOn[view.Index] && !view.Pc.IsOn).Select(view => view.Title)];
        if (stayedOff.Length > 0)
        {
            _hud.ShowToast($"{string.Join(", ", stayedOff)} stays off", "Too many watts for this fuse, a bigger one is in the shop", HudParts.Warning);
        }
        else
        {
            _hud.ShowToast("The power is back", null, HudParts.Good);
        }

        _savesSoon = true;
    }

    // ---------- views ----------

    private void SitDown(ComputerStation station)
    {
        if (!station.HasPicture)
        {
            GarageSounds.Play("denied");
            _hud.ShowToast("The monitor stays dark", Game.State.IsFuseTripped ? "The fuse has tripped" : "Press the power button of the PC first", HudParts.Warning);
            return;
        }

        Player.HasControl = false;
        _hud.ShowWalking(false);
        _hud.ShowToasts(false);
        GarageSounds.Play("chair");
        MonitorView.Enter(station, Player.Camera);
    }

    private void StandUp()
    {
        Player.HasControl = true;
        _hud.ShowWalking(true);
        _hud.ShowToasts(true);
    }

    /// <summary>A running PC asks once before it is switched off.</summary>
    private void RequestOpen(PcView view)
    {
        if (!view.HasCase && Game.State.Inventory.All(part => part.Kind != PartKinds.Case))
        {
            GarageSounds.Play("denied");
            return;
        }

        if (view.Pc.IsOn && !view.IsOpeningConfirmed)
        {
            view.IsOpeningConfirmed = true;
            _confirmLeft = ConfirmSeconds;
            return;
        }

        OpenPc(view);
    }

    private void OpenPc(PcView view)
    {
        view.IsOpeningConfirmed = false;
        if (view.Pc.IsOn)
        {
            Game.SwitchPc(view.Pc, false);
            GarageSounds.Play("power_off", view);
        }

        Player.HasControl = false;
        _hud.ShowWalking(false);
        InstallView.Enter(view, Player.Camera);
    }

    private void LeavePc(PcView view, bool switchesOn)
    {
        StandUp();
        _room.RefreshReflections();
        if (switchesOn && !view.Pc.IsOn)
        {
            SwitchPower(view);
        }
    }

    private void Unpack(PcView? view)
    {
        string names = string.Join(", ", Game.State.Package.GroupBy(part => part)
            .Select(group => (group.Count() > 1 ? $"{group.Count()} x " : "") + Game.Parts.Get(group.Key).Name));
        Game.Unpack();
        _hud.ShowToast("Unpacked", names, HudParts.Good);
        _savesSoon = true;
        if (view != null)
        {
            OpenPc(view);
        }
    }

    // ---------- pause, new game, end ----------

    private void SetPaused(bool isPaused)
    {
        IsPaused = isPaused;
        GetTree().Paused = isPaused;
        _hud.ShowPause(isPaused);
        MouseCapture.Set(!isPaused);
        if (isPaused)
        {
            Save();
        }
    }

    private void StartNewGame()
    {
        _store.Delete();
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>Everything that still plays at the end would be reported as a leak by the engine.</summary>
    public static void StopSounds(Node root)
    {
        foreach (Node player in root.FindChildren("*", "", true, false))
        {
            if (player is AudioStreamPlayer flat)
            {
                flat.Stop();
                flat.Stream = null;
            }
            else if (player is AudioStreamPlayer3D spatial)
            {
                spatial.Stop();
                spatial.Stream = null;
            }
        }
    }

    private void Quit()
    {
        Save();
        StopSounds(this);
        GetTree().Quit();
    }
}
