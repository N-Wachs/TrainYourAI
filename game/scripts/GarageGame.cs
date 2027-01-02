using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Game.Online;
using TrainYourAI.Game.Updates;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Saves;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game;

/// <summary>
/// Builds the garage, runs the simulation and switches between walking, sitting at the monitor,
/// working on an open machine, moving into the next garage and the pause menu.
/// </summary>
public partial class GarageGame : Node3D
{
    private const double SaveSeconds = 30;
    private const double ConfirmSeconds = 3;
    private const double LongestStep = 0.25;
    private const double StateSeconds = 0.1;
    private const double DarkSeconds = 0.35;
    private const float HatchDegrees = 85;

    private readonly List<MachineView> _machines = [];
    private SaveStore _store = null!;
    private GameSettings _settings = null!;
    private UpdateLog _updateLog = null!;
    private VisitStore? _visits;
    private bool _isInstaller;
    private GarageRoom _room = null!;
    private FuseBox _fuseBox = null!;
    private GarageMood _mood = null!;
    private ComputerStation _station = null!;
    private Hud _hud = null!;
    private double _sinceSave;
    private double _confirmLeft;
    private double _inventoryPause;
    private double _statePause;
    private float _heat;
    private int _tokenCombo;
    private bool _savesSoon;
    private bool _isMoving;

    /// <summary>The garage in which the player stands. The state is already ahead when a new one was bought.</summary>
    private int _shownLevel;
    private bool _isSelfTest;
    private bool _isQuitting;

    /// <summary>A change between solo and a lobby builds a new garage, so this never changes here.</summary>
    private OnlineMode _mode;
    private OnlineFlow _online = null!;
    private PlayersInRoom _players = null!;
    private bool _hasNoSaves;
    private bool _wasSaved = true;

    /// <summary>A guest has flipped the switch: these machines were on, the host decides which of them start again.</summary>
    private MachineView[]? _afterFuse;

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

    /// <summary>In the same order as in the state.</summary>
    public IReadOnlyList<MachineView> Machines => _machines;

    /// <summary>Only the PCs, without the servers.</summary>
    public IReadOnlyList<PcView> PcViews => [.. _machines.OfType<PcView>()];

    public GarageRoom Room => _room;

    public ComputerStation Station => _station;

    public FuseBox Fuse => _fuseBox;

    public PlayersInRoom Players => _players;

    public SaveFolderFlow SaveFolder { get; private set; } = null!;

    /// <summary>For the garage that is built next.</summary>
    public static (string Title, string Text)? NextToast { get; set; }

    /// <summary>A new garage is already on its way.</summary>
    public bool IsRebuilding { get; private set; }

    /// <summary>The player has bought a garage, the picture is dark or on its way there.</summary>
    public bool IsMoving => _isMoving;

    /// <summary>The menu is open. In a lobby the game continues meanwhile.</summary>
    public bool IsPaused { get; private set; }

    public override void _Ready()
    {
        // Esc has to work while the rest of the game is paused.
        ProcessMode = ProcessModeEnum.Always;
        if (OS.GetCmdlineUserArgs().Contains(UpdateInstaller.Argument))
        {
            InstallUpdate();
            return;
        }

        InputActions.Register();
        string? onlineTest = OnlineTest.GetFolder();
        _isSelfTest = OS.GetCmdlineUserArgs().Contains("selftest") || onlineTest != null;
        MouseCapture.IsAllowed = !_isSelfTest;

        // Self tests have their own folder and never touch the real save game.
        string folder = onlineTest != null ? OnlineTest.UserFolder : _isSelfTest ? "user://selftest/" : "user://";
        OnlineHub hub = OnlineHub.Instance;
        _mode = hub.Mode;
        _settings = _isSelfTest && onlineTest == null ? new GameSettings() : GameSettings.Load(folder + "settings.json");
        string standardFolder = ProjectSettings.GlobalizePath(folder);
        Directory.CreateDirectory(standardFolder);
        string saveFolder = _settings.GetSaveFolder(standardFolder);
        _hasNoSaves = _mode == OnlineMode.Solo && _settings.SaveFolder != "" && !SaveFolders.CanRead(saveFolder);
        _store = hub.Save?.Store ?? new SaveStore(saveFolder);
        if (_isSelfTest && onlineTest == null)
        {
            _store.Delete();
        }

        _updateLog = SaveStore.LoadUpdateLog();
        _visits = _isSelfTest || _mode != OnlineMode.Solo || _hasNoSaves ? null : new VisitStore(folder, _store.SavePath);
        Game = hub.Game ?? _store.LoadOrCreate(SaveStore.LoadData());
        if (_store.IsLocked && _mode == OnlineMode.Solo)
        {
            (_hasNoSaves, _visits) = (true, null);
        }

        hub.Garage = this;
        hub.Lobbies ??= onlineTest != null && !OnlineTest.UsesEpic ? new LocalLobbies(onlineTest) : new EpicLobbies(_updateLog.Current.ToString());
        GetTree().AutoAcceptQuit = false;

        // Sharper shadows inside the open PCs.
        GetViewport().PositionalShadowAtlasSize = 4096;
        BuildGarage();
        BuildViews();
        BuildOnline(hub, saveFolder);
        BuildSaveFolder(standardFolder);
        _settings.Apply(GetViewport(), Player, !_isSelfTest);
        MouseCapture.Set(true);
        if (_store.Problem != null)
        {
            _hud.ShowToast(_store.Problem, null, HudParts.Warning);
        }

        if (onlineTest != null)
        {
            OnlineTest.Start(this);
        }
        else if (_isSelfTest)
        {
            AddChild(new SelfTest(this));
        }

        if (_visits != null)
        {
            var updates = new UpdateFlow(_updateLog, _visits, _hud.Updates, () => !IsPaused && !_isMoving && Player.HasControl && _mode == OnlineMode.Solo);
            updates.QuitRequested += Quit;
            AddChild(updates);
        }
    }

    /// <summary>What connects this garage with the other players. The connection itself is in the hub and outlives the garage.</summary>
    private void BuildOnline(OnlineHub hub, string folder)
    {
        _online = new OnlineFlow(this, _hud.Online, _settings, new OnlineSaves(Path.Combine(folder, "online")), _updateLog.Current.ToString());
        _online.Closed += () => _hud.Pause.Open();
        _online.SettingsChanged += SaveSettings;
        _hud.Pause.MultiplayerPressed += () => ShowOnline(_online.Start);
        _hud.Pause.PlayersPressed += () => ShowOnline(_online.ShowPlayers);
        _hud.Pause.LeavePressed += () => ShowOnline(_mode == OnlineMode.Host ? _online.AskClosing : _online.Leave);
        _players = new PlayersInRoom(this, hub, _hud.Tags);
        AddPausable(_players);
        if (hub.Host is { } host)
        {
            host.PlayerJoined += TellJoined;
            host.PlayerLeft += TellLeft;
        }

        if (hub.Guest is { } guest)
        {
            guest.PlayerJoined += TellJoined;
            guest.PlayerLeft += TellLeft;
            guest.Updated += FollowHost;
            guest.CommandRefused += reason =>
            {
                GarageSounds.Play("denied");
                Tell(reason, "", HudParts.Warning);
            };
        }

        if (hub.Notice is { } notice && !_hasNoSaves)
        {
            // Not before the garage is complete.
            hub.Notice = null;
            Callable.From(() =>
            {
                SetPaused(true);
                ShowOnline(() => _online.ShowNotice(notice));
            }).CallDeferred();
        }
    }

    private void BuildSaveFolder(string standardFolder)
    {
        SaveFolder = new SaveFolderFlow(this, _hud.Online, _settings, standardFolder);
        SaveFolder.Closed += () => _hud.Pause.OpenSettings();
        _hud.Pause.SaveFolderPressed += () => ShowOnline(SaveFolder.Start);
        if (_hasNoSaves)
        {
            Callable.From(() =>
            {
                SetPaused(true);
                ShowOnline(SaveFolder.ShowMissing);
            }).CallDeferred();
        }
        else if (NextToast is { } toast)
        {
            _hud.ShowToast(toast.Title, toast.Text, HudParts.Good);
        }

        NextToast = null;
    }

    private void ShowOnline(Action show)
    {
        _hud.Pause.Visible = false;
        show();
    }

    private void TellJoined(OnlinePlayer player) => TellPlayer(player, "joined");

    private void TellLeft(OnlinePlayer player) => TellPlayer(player, "left");

    private void TellPlayer(OnlinePlayer player, string what)
    {
        Tell($"{player.Name} {what}", "", OnlineParts.GetColor(player.Color));
        _online.RefreshPlayers();
    }

    /// <summary>For a guest, after every message with changes.</summary>
    private void FollowHost()
    {
        if (_afterFuse is { } wereOn && !Game.State.IsFuseTripped)
        {
            _afterFuse = null;
            TellPowerBack(wereOn);
        }
    }

    private void SaveSettings()
    {
        if (!_isSelfTest || OnlineTest.GetFolder() != null)
        {
            _settings.Save();
        }
    }

    /// <summary>This is the new version without a window. It only replaces the old files and starts the game.</summary>
    private void InstallUpdate()
    {
        _isInstaller = true;
        SetProcess(false);
        SetProcessInput(false);
        try
        {
            UpdateInstaller.Run(OS.GetCmdlineUserArgs());
        }
        finally
        {
            // Without a window nobody could close it.
            GetTree().Quit();
        }
    }

    public override void _Process(double delta)
    {
        if (!IsPaused || _mode != OnlineMode.Solo)
        {
            Game.Step(Math.Min(delta, LongestStep));
            if (_mode == OnlineMode.Host)
            {
                OnlineHub.Instance.Step(delta);
            }

            if (_mode != OnlineMode.Solo)
            {
                InstallView.Follow();
            }

            HandleEvents();
            StepMoving();
            ShowState(delta);
            StepSaving(delta);
        }

        IUsable? target = Player.HasControl ? Player.Target : null;
        _hud.ShowHint(target, delta);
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

        if (_isMoving)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_hud.Updates.Visible)
        {
            if (inputEvent is InputEventKey)
            {
                _hud.Updates.GoBack();
            }

            GetViewport().SetInputAsHandled();
        }
        else if (_hud.Online.Visible)
        {
            if (inputEvent is InputEventKey)
            {
                _hud.Online.GoBack();
            }

            GetViewport().SetInputAsHandled();
        }
        else if (IsPaused)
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
        if (what == NotificationExitTree && OnlineHub.Instance?.Garage == this)
        {
            OnlineHub.Instance.Garage = null;
        }

        if (what == NotificationWMCloseRequest && !_isInstaller)
        {
            Quit();
        }
    }

    public bool Save()
    {
        _sinceSave = 0;
        _savesSoon = false;

        // The game of a lobby belongs to the host.
        bool isSaved = _mode switch
        {
            OnlineMode.Guest => true,
            _ when _hasNoSaves => true,
            OnlineMode.Host => OnlineHub.Instance.Save?.Save(Game) ?? true,
            _ => _store.Save(Game),
        };
        if (!isSaved && _wasSaved)
        {
            _hud.ShowToast("The game cannot be saved", "Check the save folder and its drive", HudParts.Bad);
        }

        _wasSaved = isSaved;
        return isSaved;
    }

    // ---------- building ----------

    private void BuildGarage()
    {
        AddChild(new Sound());
        BuildRoom();

        Interface = new PcInterface(Game);
        Interface.SoundRequested += PlayInterfaceSound;
        _station = new ComputerStation(Interface) { Transform = GaragePlaces.Monitor, HasPicture = false };
        _station.Used += SitDown;
        AddPausable(_station);

        Player = new Player();
        Player.Stepped += GarageSounds.PlayStep;
        AddPausable(Player);
        Player.PlaceAt(GaragePlaces.Player.Position, GaragePlaces.Player.LookAt);

        Package = new PackageBox(Game, Player);
        Package.Unpacked += Unpack;
        Package.HatchMoved += share => _room.HatchFlap.Rotation = new Vector3(share * Mathf.DegToRad(HatchDegrees), 0, 0);
        AddPausable(Package);

        _fuseBox = new FuseBox(Game);
        _fuseBox.Flipped += FlipFuse;
        AddPausable(_fuseBox);

        _mood = new GarageMood(Game);
        AddPausable(_mood);
        _mood.PlaceInRoom(_room);
        _mood.Board.MilestoneReached += _ => GarageSounds.Play("notification");
    }

    private void BuildRoom()
    {
        _shownLevel = Game.State.GarageLevel;
        _room = new GarageRoom(RoomPlan.Load(RoomPlan.GetRoomNumber(Game.State.GarageLevel)));
        AddPausable(_room);
    }

    private void BuildViews()
    {
        MonitorView = new MonitorView();
        MonitorView.Left += StandUp;
        AddPausable(MonitorView);

        InstallView = new InstallView(Game);
        InstallView.Left += LeaveMachine;
        InstallView.Changed += () => _savesSoon = true;
        AddPausable(InstallView);

        _hud = new Hud(Game, _settings, _updateLog, _mode, OnlineHub.Instance.LobbyName);
        AddChild(_hud);
        _hud.Updates.OpenChanged += SetStopped;
        _hud.Pause.ContinuePressed += () => SetPaused(false);
        _hud.Pause.QuitPressed += Quit;
        _hud.Pause.NewGamePressed += StartNewGame;
        _hud.Pause.SettingsChanged += () =>
        {
            _settings.Apply(GetViewport(), Player, !_isSelfTest);
            SaveSettings();
        };
    }

    private void AddPausable(Node node)
    {
        node.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(node);
    }

    // ---------- moving ----------

    /// <summary>As soon as the state has a bigger garage: dark, everything into the new room, light again. Trainings go on meanwhile.</summary>
    private void StepMoving()
    {
        if (_isMoving || Game.State.GarageLevel == _shownLevel)
        {
            return;
        }

        _isMoving = true;
        Player.HasControl = false;
        _hud.FadeOut(MoveIntoRoom);
    }

    private void MoveIntoRoom()
    {
        MonitorView.LeaveAtOnce();
        InstallView.LeaveAtOnce();
        _shownLevel = Game.State.GarageLevel;

        // The server room is the workshop with a second rack.
        if (RoomPlan.GetRoomNumber(_shownLevel) != _room.Plan.Number)
        {
            RemoveChild(_room);
            _room.Free();
            // Nobody sees the pause now, and the light and the walls of the old room leave the graphics card at once.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            BuildRoom();
            _station.Transform = GaragePlaces.Monitor;
            _fuseBox.PlaceInRoom();
            _mood.PlaceInRoom(_room);
            _machines.ForEach(view => view.PlaceInRoom());
        }

        AddMissingMachines();
        Package.PlaceInRoom();
        _players.FollowAfterMoving();
        Player.PlaceAt(GaragePlaces.Player.Position, GaragePlaces.Player.LookAt);
        _hud.StayDark(DarkSeconds);
        _isMoving = false;
        StandUp();
        GarageSounds.Play("hatch_close");
        _hud.ShowToast("You have moved", Game.Garage.Name, HudParts.Good);
        OnlineHub.Instance.ShowGarage(Game.Garage.Name);
        _savesSoon = true;
    }

    // ---------- state to garage ----------

    private void ShowState(double delta)
    {
        // A new rack belongs into the new room, not into the old one.
        if (Game.State.GarageLevel == _shownLevel)
        {
            AddMissingMachines();
        }

        if (_confirmLeft > 0 && (_confirmLeft -= delta) <= 0)
        {
            _machines.ForEach(view => view.IsOpeningConfirmed = false);
        }

        // The interface can sell parts, and a delivery changes the cards of an open machine.
        if ((_inventoryPause -= delta) <= 0)
        {
            _inventoryPause = 0.5;
            _machines.ForEach(view => view.Sync(false));
        }

        if ((_statePause -= delta) <= 0)
        {
            _statePause = StateSeconds;
            ShowJobs();
        }

        foreach (MachineView view in _machines)
        {
            view.Step(delta, Game.IsRunning(view.Pc), _heat);
        }

        _mood.Step(delta);
    }

    /// <summary>One view for every machine of the state, in the same order.</summary>
    private void AddMissingMachines()
    {
        while (_machines.Count < Game.State.Pcs.Count)
        {
            Pc pc = Game.State.Pcs[_machines.Count];
            MachineView view = pc.IsServer ? new RackView(Game, pc) : new PcView(Game, pc);
            view.OpenRequested += RequestOpen;
            view.PowerRequested += SwitchPower;
            _machines.Add(view);
            AddPausable(view);
            _room.RefreshReflections();
        }
    }

    /// <summary>Displays, lights of the work and everything else that does not have to be exact in every frame.</summary>
    private void ShowJobs()
    {
        _heat = (float)Math.Clamp((1 - Game.HeatFactor) * 2, 0, 1);
        foreach (MachineView view in _machines)
        {
            view.IsBusy = IsBusy(view.Pc);
            view.ShowJob(Game.IsRunning(view.Pc) ? MachineTexts.GetJob(Game, view.Pc) : "");
        }

        Player.HasLight = Game.State.IsFuseTripped;
        _station.HasPicture = Game.State.Pcs.Exists(Game.IsRunning);
        _station.NoPictureHint = Game.State.IsFuseTripped ? "No power, look at the fuse box" : "No picture, switch on a PC first";
        if (!_station.HasPicture && MonitorView.IsActive)
        {
            MonitorView.Leave();
        }
    }

    /// <summary>Has something to calculate at this moment.</summary>
    private bool IsBusy(Pc pc) => pc.Job.Type switch
    {
        MachineJobType.Training => Game.State.Run is { } run && (run.IsTesting || run.Task is { IsWritten: false } || Game.IsRsiRating),
        MachineJobType.Rsi => Game.IsRsiRating,
        MachineJobType.TokenSearch => Game.GetJobProblem(pc) == null,
        MachineJobType.TokenOptimize => Game.GetJobProblem(pc) == null,
        MachineJobType.Contract => Game.IsContractMeetingSpeed(pc),
        MachineJobType.Free => false,
        _ => throw new ArgumentOutOfRangeException(nameof(pc), pc.Job.Type, "No such job is known"),
    };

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
                GarageSounds.Play("notification");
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
                GarageSounds.Play("notification");
                Tell("Training finished", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.RsiGoalReached:
                GarageSounds.Play("notification");
                Tell("RSI goal reached", gameEvent.Text, HudParts.Good);
                break;
            case GameEventType.Released:
                _savesSoon = true;
                break;
            case GameEventType.TrendStarted:
                GarageSounds.Play("notification");
                Tell("Trend", $"{gameEvent.Text} models earn twice as much for a while", HudParts.Warning);
                break;
            case GameEventType.NewStage:
                GarageSounds.Play("notification");
                _mood.Celebrate();
                Tell("Your AI reached a new stage", gameEvent.Text, UiStyle.Accent);
                _savesSoon = true;
                break;
            case GameEventType.Purchase:
                _savesSoon = true;
                break;
            case GameEventType.TokensTrimmed:
                GarageSounds.Play("notification");
                Tell("Tokenizer over its limit", $"{gameEvent.Text} lost {MachineTexts.Count((int)gameEvent.Value, "random token")}", HudParts.Warning);
                break;
            case GameEventType.ContractArrived:
                GarageSounds.Play("notification");
                Tell("New hosting contract", $"{gameEvent.Text} offers {NumberTexts.Money(gameEvent.Value)}", UiStyle.Orange);
                break;
            case GameEventType.ContractCompleted:
                GarageSounds.Play("notification");
                Tell("Contract completed", $"{gameEvent.Text} paid {NumberTexts.Money(gameEvent.Value)}", HudParts.Good);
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

    private void SwitchPower(MachineView view)
    {
        Pc pc = view.Pc;
        if (pc.IsOn)
        {
            Game.SwitchPc(pc, false);
            GarageSounds.Play("power_off", view);
            _savesSoon = true;
            return;
        }

        if (_players.GetWorkers(view) is { } workers)
        {
            GarageSounds.Play("denied", view);
            _hud.ShowToast($"{view.Title} stays off", $"{workers} still works on it", HudParts.Warning);
            return;
        }

        if (Game.GetPowerProblem(pc) is { } problem)
        {
            GarageSounds.Play("denied", view);
            _hud.ShowToast($"{view.Title} stays off", problem, HudParts.Warning);
            return;
        }

        if (!Game.SwitchPc(pc, true))
        {
            GarageSounds.Play("denied", view);
            return;
        }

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
        MachineView[] wereOn = [.. _machines.Where(view => view.Pc.IsOn)];
        Game.ResetFuse();
        Sound.Instance?.PlayAt("fuse_switch", GaragePlaces.FuseBox);
        _savesSoon = true;
        if (Game.IsCopy)
        {
            _afterFuse = wereOn;
            return;
        }

        TellPowerBack(wereOn);
    }

    private void TellPowerBack(MachineView[] wereOn)
    {
        string[] stayedOff = [.. wereOn.Where(view => !view.Pc.IsOn).Select(view => view.Title)];
        if (stayedOff.Length > 0)
        {
            _hud.ShowToast($"{string.Join(", ", stayedOff)} stays off", "Too many watts for this fuse, a bigger one is in the shop", HudParts.Warning);
        }
        else
        {
            _hud.ShowToast("The power is back", null, HudParts.Good);
        }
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
        MonitorView.Enter(station, Player.Camera);
    }

    private void StandUp()
    {
        // In a lobby everybody can be sent here, also with an open menu.
        Player.HasControl = !IsPaused;
        _hud.ShowWalking(true);
        _hud.ShowToasts(true);
    }

    /// <summary>A running machine asks once before it is switched off.</summary>
    private void RequestOpen(MachineView view)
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

        OpenMachine(view);
    }

    private void OpenMachine(MachineView view)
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

        // So nobody can switch it on meanwhile.
        _players.SendNow();
    }

    private void LeaveMachine(MachineView view, bool switchesOn)
    {
        StandUp();
        _room.RefreshReflections();

        // The host must know that this player is gone before the machine can start.
        _players.SendNow();
        if (switchesOn && _players.GetWorkers(view) is { } workers)
        {
            _players.StartAfterwards(view);
            _hud.ShowToast($"{view.Title} starts later", $"{workers} still works on it", HudParts.Good);
        }
        else if (switchesOn && !view.Pc.IsOn)
        {
            SwitchPower(view);
        }
    }

    private void Unpack(MachineView? view)
    {
        string names = string.Join(", ", Game.State.Package.GroupBy(part => part)
            .Select(group => (group.Count() > 1 ? $"{group.Count()} x " : "") + Game.Parts.Get(group.Key).Name));
        Game.Unpack();
        _hud.ShowToast("Unpacked", names, HudParts.Good);
        _savesSoon = true;
        if (view != null)
        {
            OpenMachine(view);
        }
    }

    // ---------- pause, new game, end ----------

    private void SetPaused(bool isPaused)
    {
        _hud.ShowPause(isPaused);
        SetStopped(isPaused);
        if (_mode != OnlineMode.Solo)
        {
            Player.HasControl = !isPaused;
        }
    }

    /// <summary>Everything in the garage stands still, for the pause menu and for the windows about updates.</summary>
    private void SetStopped(bool isPaused)
    {
        IsPaused = isPaused;
        GetTree().Paused = isPaused && _mode == OnlineMode.Solo;
        MouseCapture.Set(!isPaused);
        if (isPaused)
        {
            Save();
        }
    }

    private void StartNewGame()
    {
        _store.Delete();
        Rebuild();
    }

    /// <summary>Everything new from the start, also for the way into a lobby and back.</summary>
    public void Rebuild()
    {
        IsRebuilding = true;
        SetProcess(false);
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

    public async void Quit()
    {
        if (_isQuitting)
        {
            return;
        }

        _isQuitting = true;
        Save();
        await OnlineHub.Instance.Disconnect();
        StopSounds(this);
        GetTree().Quit();
    }
}
