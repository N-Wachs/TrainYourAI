using System.Security.Cryptography;
using System.Text;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Online;

/// <summary>
/// The host of a lobby: lets guests in, carries out their commands and tells everybody what has changed. Somebody else
/// has to call Step of the game and has to bring the messages.
/// </summary>
public sealed class HostSession : ILobbySession
{
    /// <summary>The number of the host in the list of players.</summary>
    public const int HostNumber = 0;

    private const double UpdateSeconds = 0.12;

    /// <summary>After a command the result does not wait for the usual time.</summary>
    private const double QuickUpdateSeconds = 0.03;
    private const double ChecksumSeconds = 10;
    private const double HelloSeconds = 10;
    private const double StateRequestSeconds = 2;

    /// <summary>Longer than for a guest, because loading the garage can take a while on a slow PC.</summary>
    private const double LongestSilence = 30;
    private const double LongestStep = 0.25;
    private const double PresenceSeconds = 1 / 15d;
    private const double CommandsPerSecond = 40;
    private const double MostCommandsAtOnce = 120;

    /// <summary>Twice as many as the game sends. More of them only count with their newest one.</summary>
    private const double PresencesPerSecond = 30;

    private readonly Game _game;
    private readonly IOnlineLink _link;
    private readonly string _version;
    private readonly byte[]? _password;
    private readonly Random _random;
    private readonly StateSender _sender;
    private readonly Dictionary<long, Guest> _guests = [];
    private readonly Dictionary<string, int> _wrongPasswords = [];
    private readonly HashSet<string> _removed = [];
    private readonly Dictionary<int, Presence> _presences = [];
    private readonly HashSet<int> _moved = [];

    /// <summary>Machines that start as soon as nobody works on them any more, and the player who wants it.</summary>
    private readonly Dictionary<int, int> _powerAfterwards = [];
    private double _sincePresence;
    private int _sentPlan;
    private int _packageLevel;
    private double _sinceUpdate;
    private double _sinceChecksum;
    private bool _isUpdateUrgent;
    private bool _isClosed;
    private int _lastNumber;

    /// <param name="password">Null for an open lobby.</param>
    public HostSession(Game game, IOnlineLink link, string version, string lobbyName, string hostName, string? password, Random? random = null)
    {
        _game = game;
        _link = link;
        _version = version;
        LobbyName = lobbyName;
        _password = password == null ? null : Hash(password);
        _random = random ?? new Random();
        _sender = new StateSender(game);
        Self = new OnlinePlayer(HostNumber, hostName, ChooseColor());
        Players = [Self];
        _packageLevel = game.State.GarageLevel;
        Plan = new TrainingPlan(game);
    }

    /// <summary>The package was taken, put down or has come back to the garage door.</summary>
    public event Action? PackageChanged;

    /// <summary>A machine could not start afterwards as the host wanted. With the reason.</summary>
    public event Action<string>? StartFailed;

    public event Action<OnlinePlayer>? PlayerJoined;

    public event Action<OnlinePlayer>? PlayerLeft;

    public string LobbyName { get; }

    public bool HasPassword => _password != null;

    public OnlinePlayer Self { get; }

    /// <summary>Of the host and all guests, by their numbers.</summary>
    public IReadOnlyDictionary<int, Presence> Presences => _presences;

    public PackageState Package { get; private set; } = PackageState.AtDoor;

    /// <summary>What all players choose together for the next training.</summary>
    public TrainingPlan Plan { get; }

    /// <summary>Nobody may put the package where the others cannot reach it. The garage knows its walls.</summary>
    public Func<Spot, bool> IsInRoom { get; set; } = spot => Math.Abs(spot.X) < 6 && Math.Abs(spot.Z) < 6;

    /// <summary>The host first, then the guests in the order in which they came.</summary>
    public IReadOnlyList<OnlinePlayer> Players { get; private set; }

    /// <summary>A new connection. It only becomes a player after the right first message.</summary>
    /// <param name="userId">Always the same for the same person, so a removed player cannot simply come back.</param>
    public void Connect(long peer, string userId) => _guests[peer] = new Guest(userId);

    public void Disconnect(long peer)
    {
        if (_guests.Remove(peer, out Guest? guest) && guest.Player is { } player)
        {
            _game.RemovePlayer(player.Number);
            DropPackage(player.Number);
            _presences.Remove(player.Number);
            _moved.Remove(player.Number);
            Plan.ReleaseAll(player.Number);
            UpdateOpenMachines();
            TellPlayers();
            PlayerLeft?.Invoke(player);
        }
    }

    public void Receive(long peer, byte[] bytes)
    {
        if (_isClosed || !_guests.TryGetValue(peer, out Guest? guest) || guest.IsLeaving)
        {
            return;
        }

        guest.Silence = 0;
        OnlineMessage? received = OnlineMessage.Read(bytes, OnlineMessage.LongestFromGuest);
        if (guest.Player != null && IsLimited(received))
        {
            if (guest.Commands < 1)
            {
                // Nobody clicks that fast.
                return;
            }

            guest.Commands--;
        }

        switch (received)
        {
            case SignOfLife when guest.Player != null:
                break;
            case PresenceMessage message when guest.Player is { } player:
                guest.Latest = message.Presence;
                if (guest.Presences >= 1)
                {
                    guest.Presences--;
                    ShowLatest(guest, player);
                }

                break;
            case Online.TakePackage when guest.Player is { } player:
                if (!Take(player.Number))
                {
                    Send(peer, new PackageMessage(Package));
                }

                break;
            case PutPackage put when guest.Player is { } player:
                Put(player.Number, put.Place);
                break;
            case PowerAfterwards power when guest.Player is { } player:
                ShowLatest(guest, player);
                StartAfterwards(power.Machine, player.Number);
                break;
            case EditMessage message when guest.Player is { } player:
                ShowLatest(guest, player);
                guest.SeenEdit = message.Number;
                Plan.Apply(message.Edit, player.Number);
                break;
            case Hello hello when guest.Player == null:
                LetIn(peer, guest, hello);
                break;
            case CommandMessage message when guest.Player is { } player:
                Execute(peer, guest, player, message.Command);
                break;
            case StateRequest when guest.Player != null:
                guest.NeedsState = true;
                break;
            default:
                // The real game never sends anything else.
                End(peer, guest);
                break;
        }
    }

    public void Step(double seconds)
    {
        if (_isClosed)
        {
            return;
        }

        foreach ((long peer, Guest guest) in _guests.ToArray())
        {
            guest.Age += seconds;
            guest.SinceState += seconds;
            guest.Silence += Math.Min(seconds, LongestStep);
            guest.Commands = Math.Min(MostCommandsAtOnce, guest.Commands + seconds * CommandsPerSecond);
            guest.Presences = Math.Min(PresencesPerSecond, guest.Presences + seconds * PresencesPerSecond);
            if (guest is { Player: { } moved, Presences: >= 1 })
            {
                ShowLatest(guest, moved);
            }

            if (guest is { Player: null, IsLeaving: false, Age: > HelloSeconds })
            {
                End(peer, guest);
            }
            else if (guest is { Player: not null, Silence: > LongestSilence })
            {
                End(peer, guest);
                Disconnect(peer);
            }
        }

        // Unpacked, or a new one comes, or everybody has moved.
        if (Package != PackageState.AtDoor && (_game.State.Package.Count == 0 || _game.State.GarageLevel != _packageLevel))
        {
            SetPackage(PackageState.AtDoor);
        }

        _packageLevel = _game.State.GarageLevel;
        Plan.Update();
        if (Players.Count == 1)
        {
            // Nobody is there to hear about it.
            _game.TakeSharedEvents();
            return;
        }

        _sincePresence += seconds;
        if (_sincePresence >= PresenceSeconds)
        {
            SendPresences();
            SendPlan();
        }

        _sinceUpdate += seconds;
        _sinceChecksum += seconds;
        if (_sinceUpdate >= (_isUpdateUrgent ? QuickUpdateSeconds : UpdateSeconds))
        {
            SendUpdate();
        }
    }

    /// <param name="number">0 for the host itself.</param>
    public void SetPresence(int number, Presence presence)
    {
        presence = presence.Clean();
        if (_presences.GetValueOrDefault(number) != presence)
        {
            _presences[number] = presence;
            _moved.Add(number);
            if (presence.Page != Presence.TrainingPage)
            {
                // Otherwise a slider would stay locked if the player leaves in the middle of a movement.
                Plan.ReleaseAll(number);
            }

            if (presence.Activity == Activity.AtMachine && _powerAfterwards.GetValueOrDefault(presence.Machine, -1) == number)
            {
                // Back again, so the old wish does not count any more.
                _powerAfterwards.Remove(presence.Machine);
            }

            UpdateOpenMachines();
        }
    }

    public void SendPresence(Presence presence) => SetPresence(HostNumber, presence);

    public bool EditPlan(PlanEdit edit) => Plan.Apply(edit, HostNumber);

    public void TakePackage()
    {
        if (!Take(HostNumber))
        {
            PackageChanged?.Invoke();
        }
    }

    public void PutPackage(Spot place) => Put(HostNumber, place);

    public void StartAfterwards(int machine) => StartAfterwards(machine, HostNumber);

    /// <returns>False if somebody else has it or there is none.</returns>
    private bool Take(int number)
    {
        if (Package.Carrier != null || _game.State.Package.Count == 0)
        {
            return false;
        }

        SetPackage(new PackageState(number, null));
        return true;
    }

    private void Put(int number, Spot place)
    {
        if (Package.Carrier == number)
        {
            SetPackage(PutDown(place));
        }
    }

    /// <summary>As soon as the last player has left this machine it is switched on.</summary>
    /// <param name="player">Who wants it.</param>
    private void StartAfterwards(int machine, int player)
    {
        if (machine >= 0 && machine < _game.State.Pcs.Count)
        {
            _powerAfterwards[machine] = player;
            UpdateOpenMachines();
        }
    }

    /// <summary>The player has to leave and cannot come back into this lobby.</summary>
    public void Remove(int number)
    {
        foreach ((long peer, Guest guest) in _guests.ToArray())
        {
            if (guest.Player?.Number == number)
            {
                _removed.Add(guest.UserId);
                Send(peer, new Goodbye(true));
                End(peer, guest);
                Disconnect(peer);
            }
        }
    }

    /// <summary>Says goodbye to everybody. The connections themselves have to be closed afterwards.</summary>
    public void Close()
    {
        if (!_isClosed)
        {
            _isClosed = true;
            SendToAll(new Goodbye(false));
        }
    }

    /// <summary>
    /// Only what is named here is free, so a new message always has the limit. Places and the whole state have their own one,
    /// a slider has to become free in any case, and whoever sends rubbish has to go at once.
    /// </summary>
    private static bool IsLimited(OnlineMessage? message) =>
        message is not (null or Hello or SignOfLife or PresenceMessage or StateRequest or EditMessage { Edit: ReleaseSlider });

    private void LetIn(long peer, Guest guest, Hello hello)
    {
        string name = OnlineRules.Clean(hello.Name, OnlineRules.LongestName);
        int wrong = _wrongPasswords.GetValueOrDefault(guest.UserId);
        RefusalReason? reason = hello.Version != _version ? RefusalReason.OtherVersion
            : _removed.Contains(guest.UserId) ? RefusalReason.Removed
            : wrong >= OnlineRules.PasswordAttempts ? RefusalReason.TooManyAttempts
            : Players.Count >= OnlineRules.MostPlayers ? RefusalReason.Full
            : !OnlineRules.IsName(name) ? RefusalReason.BadName
            : IsRightPassword(hello.Password) ? null : RefusalReason.WrongPassword;
        if (reason == RefusalReason.WrongPassword)
        {
            _wrongPasswords[guest.UserId] = ++wrong;
        }

        if (reason != null)
        {
            Send(peer, new Refused(reason.Value, Math.Max(0, OnlineRules.PasswordAttempts - wrong)));
            End(peer, guest);
            return;
        }

        _wrongPasswords.Remove(guest.UserId);

        // The others get the changes up to now first, then the next update fits for everybody.
        SendUpdate();
        var player = new OnlinePlayer(++_lastNumber, name, ChooseColor());
        guest.Player = player;
        TellPlayers(except: peer);
        Send(peer, new Welcome(player.Number, LobbyName, [.. Players], _sender.CreateFull()));
        Send(peer, new PresencesMessage(new Dictionary<int, Presence>(_presences)));
        Send(peer, new PackageMessage(Package));
        Send(peer, new PlanMessage(Plan.CreateState(), 0));
        PlayerJoined?.Invoke(player);
    }

    private void Execute(long peer, Guest guest, OnlinePlayer player, GameCommand command)
    {
        ShowLatest(guest, player);
        bool isDone = _game.Execute(command, player.Number);
        _isUpdateUrgent = true;
        if (!isDone && _game.GetRefusal(command) is { } refusal)
        {
            Send(peer, new CommandRefused(refusal));
        }
    }

    private void SendUpdate()
    {
        bool withChecksum = _sinceChecksum >= ChecksumSeconds;
        _sinceUpdate = 0;
        _sinceChecksum = withChecksum ? 0 : _sinceChecksum;
        _isUpdateUrgent = false;
        SendToAll(new StateMessage(_sender.CreateUpdate(withChecksum)));
        foreach ((long peer, Guest guest) in _guests)
        {
            if (guest is { NeedsState: true, IsLeaving: false, SinceState: >= StateRequestSeconds })
            {
                guest.NeedsState = false;
                guest.SinceState = 0;
                Send(peer, new StateMessage(_sender.CreateFull()));
            }
        }
    }

    /// <summary>Everybody only gets the others.</summary>
    private void SendPresences()
    {
        _sincePresence = 0;
        foreach ((long peer, Guest guest) in _guests)
        {
            if (guest is not { Player: { } player, IsLeaving: false })
            {
                continue;
            }

            Dictionary<int, Presence> moved = _moved.Where(number => number != player.Number).ToDictionary(number => number, number => _presences[number]);
            if (moved.Count > 0)
            {
                Send(peer, new PresencesMessage(moved));
            }
        }

        _moved.Clear();
    }

    /// <summary>To everybody after a change, and to a guest whose own change was not possible.</summary>
    private void SendPlan()
    {
        PlanState? plan = null;
        foreach ((long peer, Guest guest) in _guests)
        {
            if (guest is { Player: not null, IsLeaving: false } && (Plan.Changes != _sentPlan || guest.SeenEdit != guest.ToldEdit))
            {
                guest.ToldEdit = guest.SeenEdit;
                Send(peer, new PlanMessage(plan ??= Plan.CreateState(), guest.SeenEdit));
            }
        }

        _sentPlan = Plan.Changes;
    }

    private void SetPackage(PackageState package)
    {
        Package = package;
        SendToAll(new PackageMessage(package));
        PackageChanged?.Invoke();
    }

    /// <summary>The carrier is gone, the package stays where he was.</summary>
    private void DropPackage(int number)
    {
        if (Package.Carrier == number)
        {
            Presence? last = _presences.GetValueOrDefault(number);
            SetPackage(last == null ? PackageState.AtDoor : PutDown(new Spot(last.X, 0, last.Z, last.Yaw)));
        }
    }

    private PackageState PutDown(Spot place) => float.IsFinite(place.X + place.Z + place.Yaw) && IsInRoom(place)
        ? new PackageState(null, place with { Y = 0 })
        : PackageState.AtDoor;

    private void ShowLatest(Guest guest, OnlinePlayer player)
    {
        if (guest.Latest is { } latest)
        {
            guest.Latest = null;
            SetPresence(player.Number, latest);
        }
    }

    private void UpdateOpenMachines()
    {
        IReadOnlySet<int> before = _game.OpenMachines;
        _game.OpenMachines = Online.OpenMachines.Find(_presences.Values);
        foreach (int machine in _game.OpenMachines.Where(machine => !before.Contains(machine)))
        {
            // Somebody has switched it on in the moment before the host knew that it is open.
            if (machine >= 0 && machine < _game.State.Pcs.Count && _game.State.Pcs[machine].IsOn)
            {
                _game.SwitchPc(_game.State.Pcs[machine], false);
                _isUpdateUrgent = true;
            }
        }

        foreach ((int machine, int player) in _powerAfterwards.Where(wish => !_game.OpenMachines.Contains(wish.Key)).ToArray())
        {
            _powerAfterwards.Remove(machine);
            _isUpdateUrgent = true;
            Pc pc = _game.State.Pcs[machine];
            if (!pc.IsOn && !_game.SwitchPc(pc, true) && _game.GetPowerProblem(pc) is { } problem)
            {
                TellStartFailed(player, problem);
            }
        }
    }

    private void TellStartFailed(int player, string problem)
    {
        if (player == HostNumber)
        {
            StartFailed?.Invoke(problem);
        }

        foreach ((long peer, Guest guest) in _guests)
        {
            if (guest.Player?.Number == player)
            {
                Send(peer, new CommandRefused(problem));
            }
        }
    }

    private void TellPlayers(long? except = null)
    {
        Players = [Self, .. _guests.Values.Select(guest => guest.Player).OfType<OnlinePlayer>().OrderBy(player => player.Number)];
        SendToAll(new PlayersChanged([.. Players]), except);
    }

    private void SendToAll(OnlineMessage message, long? except = null)
    {
        byte[]? bytes = null;
        foreach ((long peer, Guest guest) in _guests)
        {
            if (guest is { Player: not null, IsLeaving: false } && peer != except)
            {
                _link.Send(peer, bytes ??= message.Write());
            }
        }
    }

    private void Send(long peer, OnlineMessage message) => _link.Send(peer, message.Write());

    private void End(long peer, Guest guest)
    {
        guest.IsLeaving = true;
        _link.Disconnect(peer);
    }

    /// <summary>A random one that nobody has.</summary>
    private PlayerColor ChooseColor()
    {
        PlayerColor[] free = [.. Enum.GetValues<PlayerColor>().Where(color => Players?.All(player => player.Color != color) ?? true)];
        return free[_random.Next(free.Length)];
    }

    private bool IsRightPassword(string? password) =>
        _password == null || (password != null && CryptographicOperations.FixedTimeEquals(Hash(password), _password));

    private static byte[] Hash(string password) => SHA256.HashData(Encoding.UTF8.GetBytes(password));

    private sealed class Guest(string userId)
    {
        public string UserId { get; } = userId;

        /// <summary>Null until the first message was right.</summary>
        public OnlinePlayer? Player { get; set; }

        public double Age { get; set; }

        public double Silence { get; set; }

        /// <summary>How many commands are allowed right now.</summary>
        public double Commands { get; set; } = MostCommandsAtOnce;

        /// <summary>How many changes of the place are allowed right now.</summary>
        public double Presences { get; set; } = PresencesPerSecond;

        /// <summary>Not shown yet, because there were too many.</summary>
        public Presence? Latest { get; set; }

        /// <summary>Number of the last change of the plan that came from this guest.</summary>
        public int SeenEdit { get; set; }

        /// <summary>Up to which change the guest has an answer.</summary>
        public int ToldEdit { get; set; }

        public bool NeedsState { get; set; }

        public double SinceState { get; set; } = StateRequestSeconds;

        public bool IsLeaving { get; set; }
    }
}
