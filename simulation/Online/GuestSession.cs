using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Online;

public enum GuestState
{
    /// <summary>Waits for the answer to the first message.</summary>
    Joining,
    Playing,
    Refused,
    Removed,

    /// <summary>The host has closed the lobby.</summary>
    Closed,

    /// <summary>The host sends something that this game does not understand.</summary>
    Failed,

    /// <summary>Nothing has arrived for a long time.</summary>
    Silent,
}

/// <summary>A guest in the lobby of somebody else, with a copy of the game of the host.</summary>
public sealed class GuestSession : ILobbySession
{
    private const double LongestSilence = 12;
    private const double SignOfLifeSeconds = 3;

    /// <summary>A moved slider is not sent more often.</summary>
    private const double EditSeconds = 1 / 15d;

    /// <summary>If this game itself has stood still, for example while loading, that is not the silence of the host.</summary>
    private const double LongestStep = 0.25;

    private readonly GameData _data;
    private readonly IOnlineLink _link;
    private readonly long _host;
    private readonly Dictionary<int, Presence> _presences = [];

    /// <summary>Own changes of the plan that the host has not answered yet, the oldest first.</summary>
    private readonly List<(int Number, PlanEdit Edit)> _openEdits = [];
    private int _lastEdit;
    private int _sentEdit;
    private double _sinceEdit;
    private Presence? _own;
    private bool _waitsForState;
    private int _number = -1;
    private double _silence;
    private double _sinceSign;

    /// <param name="host">Number of the connection to the host.</param>
    public GuestSession(GameData data, IOnlineLink link, long host, string version, string name, string? password)
    {
        _data = data;
        _link = link;
        _host = host;
        Send(new Hello(version, name, password));
    }

    public event Action<OnlinePlayer>? PlayerJoined;

    public event Action<OnlinePlayer>? PlayerLeft;

    /// <summary>The host has refused a command. With a short reason for the player.</summary>
    public event Action<string>? CommandRefused;

    /// <summary>The copy has changed.</summary>
    public event Action? Updated;

    public GuestState State { get; private set; }

    /// <summary>Why the host did not let the player in.</summary>
    public Refused? Refusal { get; private set; }

    /// <summary>Null while joining.</summary>
    public Game? Game { get; private set; }

    public string LobbyName { get; private set; } = "";

    public IReadOnlyList<OnlinePlayer> Players { get; private set; } = [];

    public OnlinePlayer? Self => Players.FirstOrDefault(player => player.Number == _number);

    public OnlinePlayer? Host => Players.FirstOrDefault(player => player.IsHost);

    /// <summary>Of all other players, by their numbers.</summary>
    public IReadOnlyDictionary<int, Presence> Presences => _presences;

    public PackageState Package { get; private set; } = PackageState.AtDoor;

    /// <summary>Also as the answer if somebody else was faster.</summary>
    public event Action? PackageChanged;

    /// <summary>Where this player is now. The caller decides how often.</summary>
    public void SendPresence(Presence presence)
    {
        presence = presence.Clean();
        if (presence != _own)
        {
            _own = presence;
            Send(new PresenceMessage(presence));
            UpdateOpenMachines();
        }
    }

    /// <summary>What all players choose together for the next training. Null while joining.</summary>
    public TrainingPlan? Plan { get; private set; }

    /// <summary>Shows the change at once. If somebody else was faster, the answer of the host takes it back.</summary>
    public bool EditPlan(PlanEdit edit)
    {
        if (Plan?.Apply(edit, _number) != true)
        {
            return false;
        }

        if (edit is MoveSlider move && _lastEdit > _sentEdit && _openEdits is [.., { Edit: MoveSlider last }] && last.Slider == move.Slider)
        {
            _openEdits[^1] = (_lastEdit, edit);
            return true;
        }

        _openEdits.Add((++_lastEdit, edit));
        if (edit is not MoveSlider)
        {
            SendEdits();
        }

        return true;
    }

    public void TakePackage() => Send(new TakePackage());

    public void PutPackage(Spot place) => Send(new PutPackage(place));

    public void StartAfterwards(int machine) => Send(new PowerAfterwards(machine));

    public void Step(double seconds)
    {
        if (State != GuestState.Playing)
        {
            return;
        }

        _sinceSign += seconds;
        if (_sinceSign >= SignOfLifeSeconds)
        {
            _sinceSign = 0;
            Send(new SignOfLife());
        }

        _sinceEdit += seconds;
        if (_sinceEdit >= EditSeconds)
        {
            SendEdits();
        }

        _silence += Math.Min(seconds, LongestStep);
        if (_silence > LongestSilence)
        {
            State = GuestState.Silent;
        }
    }

    public void Receive(byte[] bytes)
    {
        _silence = 0;
        if (State is not (GuestState.Joining or GuestState.Playing))
        {
            return;
        }

        switch (OnlineMessage.Read(bytes, OnlineMessage.LongestFromHost))
        {
            case Welcome welcome when State == GuestState.Joining:
                Start(welcome);
                break;
            case Refused refused when State == GuestState.Joining:
                Refusal = refused;
                State = GuestState.Refused;
                break;
            case StateMessage message when Game != null:
                Apply(message.Update);
                break;
            case PresencesMessage message when Game != null:
                foreach ((int number, Presence presence) in message.Presences.Where(entry => entry.Value != null && Players.Any(player => player.Number == entry.Key)))
                {
                    _presences[number] = presence.Clean();
                }

                UpdateOpenMachines();
                break;
            case PackageMessage message when Game != null:
                Package = message.Package;
                PackageChanged?.Invoke();
                break;
            case PlanMessage message when Game != null:
                FollowPlan(message);
                break;
            case PlayersChanged changed when Game != null:
                ChangePlayers(Clean(changed.Players));
                break;
            case CommandRefused refused when Game != null:
                CommandRefused?.Invoke(OnlineRules.Clean(refused.Reason, 60));
                break;
            case Goodbye goodbye:
                State = goodbye.IsRemoved ? GuestState.Removed : GuestState.Closed;
                break;
            default:
                State = GuestState.Failed;
                break;
        }
    }

    private void Start(Welcome welcome)
    {
        try
        {
            Players = Clean(welcome.Players);
            Game = Game.CreateCopy(_data, welcome.State, command => Send(new CommandMessage(command)));
            Plan = new TrainingPlan(Game);
        }
        catch (Exception error) when (IsBadData(error))
        {
            State = GuestState.Failed;
            return;
        }

        _number = welcome.Number;
        LobbyName = OnlineRules.Clean(welcome.LobbyName, OnlineRules.LongestLobbyName);
        State = GuestState.Playing;
    }

    private void SendEdits()
    {
        _sinceEdit = 0;
        foreach ((int number, PlanEdit edit) in _openEdits.Where(open => open.Number > _sentEdit))
        {
            Send(new EditMessage(number, edit));
        }

        _sentEdit = _lastEdit;
    }

    /// <summary>The plan of the host, and on top of it the own changes that it does not know yet.</summary>
    private void FollowPlan(PlanMessage message)
    {
        try
        {
            Plan!.Load(message.Plan);
        }
        catch (Exception error) when (IsBadData(error))
        {
            State = GuestState.Failed;
            return;
        }

        _openEdits.RemoveAll(open => open.Number <= message.Seen);
        foreach ((_, PlanEdit edit) in _openEdits)
        {
            Plan.Apply(edit, _number);
        }
    }

    private void Apply(StateUpdate update)
    {
        if (_waitsForState && !update.IsFull)
        {
            return;
        }

        try
        {
            _waitsForState = !Game!.Apply(update);
        }
        catch (Exception error) when (IsBadData(error))
        {
            _waitsForState = true;
        }

        if (_waitsForState)
        {
            Send(new StateRequest());
        }

        Updated?.Invoke();
    }

    private void ChangePlayers(List<OnlinePlayer> players)
    {
        IReadOnlyList<OnlinePlayer> before = Players;
        Players = players;
        foreach (OnlinePlayer player in players.Where(player => before.All(other => other.Number != player.Number)))
        {
            PlayerJoined?.Invoke(player);
        }

        foreach (OnlinePlayer player in before.Where(player => players.All(other => other.Number != player.Number)))
        {
            _presences.Remove(player.Number);
            UpdateOpenMachines();
            PlayerLeft?.Invoke(player);
        }
    }

    private void UpdateOpenMachines()
    {
        if (Game != null)
        {
            Game.OpenMachines = Online.OpenMachines.Find(_own == null ? _presences.Values : _presences.Values.Append(_own));
        }
    }

    private void Send(OnlineMessage message) => _link.Send(_host, message.Write());

    private static List<OnlinePlayer> Clean(List<OnlinePlayer> players) =>
        [.. players.Where(player => player != null).Take(OnlineRules.MostPlayers).Select(player => player with { Name = OnlineRules.Clean(player.Name, OnlineRules.LongestName) })];

    private static bool IsBadData(Exception error) =>
        error is InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or FormatException or KeyNotFoundException
            or ArgumentException or NullReferenceException or OverflowException or NotSupportedException;
}
