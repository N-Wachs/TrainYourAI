using System.Security.Cryptography;
using System.Text;

namespace TrainYourAI.Simulation.Online;

/// <summary>
/// The host of a lobby: lets guests in, carries out their commands and tells everybody what has changed. Somebody else
/// has to call Step of the game and has to bring the messages.
/// </summary>
public sealed class HostSession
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
    private const double CommandsPerSecond = 40;
    private const double MostCommandsAtOnce = 120;

    private readonly Game _game;
    private readonly IOnlineLink _link;
    private readonly string _version;
    private readonly byte[]? _password;
    private readonly Random _random;
    private readonly StateSender _sender;
    private readonly Dictionary<long, Guest> _guests = [];
    private readonly Dictionary<string, int> _wrongPasswords = [];
    private readonly HashSet<string> _removed = [];
    private readonly OnlinePlayer _self;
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
        _self = new OnlinePlayer(HostNumber, hostName, ChooseColor());
        Players = [_self];
    }

    public event Action<OnlinePlayer>? PlayerJoined;

    public event Action<OnlinePlayer>? PlayerLeft;

    public string LobbyName { get; }

    public bool HasPassword => _password != null;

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
        switch (OnlineMessage.Read(bytes, OnlineMessage.LongestFromGuest))
        {
            case SignOfLife when guest.Player != null:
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

        if (Players.Count == 1)
        {
            // Nobody is there to hear about it.
            _game.TakeSharedEvents();
            return;
        }

        _sinceUpdate += seconds;
        _sinceChecksum += seconds;
        if (_sinceUpdate >= (_isUpdateUrgent ? QuickUpdateSeconds : UpdateSeconds))
        {
            SendUpdate();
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
        PlayerJoined?.Invoke(player);
    }

    private void Execute(long peer, Guest guest, OnlinePlayer player, GameCommand command)
    {
        if (guest.Commands < 1)
        {
            // Nobody clicks that fast.
            return;
        }

        guest.Commands--;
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

    private void TellPlayers(long? except = null)
    {
        Players = [_self, .. _guests.Values.Select(guest => guest.Player).OfType<OnlinePlayer>().OrderBy(player => player.Number)];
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

        public bool NeedsState { get; set; }

        public double SinceState { get; set; } = StateRequestSeconds;

        public bool IsLeaving { get; set; }
    }
}
