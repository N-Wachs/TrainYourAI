using EOSG;
using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Online;

public enum OnlineMode
{
    Solo,
    Host,
    Guest,
}

/// <summary>Why the player is back in the own garage without having asked for it.</summary>
public enum OnlineEnd
{
    Removed,
    Closed,
    Lost,

    /// <summary>This player was the host, and the lobby is gone.</summary>
    LostAsHost,
}

/// <param name="Lobby">For "Join again".</param>
public sealed record OnlineNotice(OnlineEnd End, string HostName, LobbyEntry? Lobby, string? Password);

/// <summary>How an attempt to join ended. The refusal is only there if the host has answered with no.</summary>
public sealed record JoinOutcome(JoinResult Result, Refused? Refusal = null);

/// <summary>
/// The connection to other players. It is always there and stays while the garage is built again, because every change between
/// the own garage and the one of a lobby loads the whole scene anew. Then the new garage takes its game from here.
/// </summary>
public partial class OnlineHub : Node, IOnlineLink
{
    private const long HostPeer = 1;
    private const double AnswerSeconds = 15;

    /// <summary>So long a last message has time to arrive, and the other side to leave by itself.</summary>
    private const double GoodbyeSeconds = 1.5;
    private const double LeaveSeconds = 2;

    private readonly Dictionary<long, PacketStream> _streams = [];
    private SceneMultiplayer _network = null!;
    private LobbyEntry? _lobby;
    private string? _password;
    private CancellationTokenSource? _joining;
    private bool _isLeaving;

    public static OnlineHub Instance { get; private set; } = null!;

    public OnlineMode Mode { get; private set; }

    public HostSession? Host { get; private set; }

    public GuestSession? Guest { get; private set; }

    /// <summary>One of the two, for everything that is the same for a host and a guest. Null outside of a lobby.</summary>
    public ILobbySession? Session => (ILobbySession?)Host ?? Guest;

    /// <summary>The game of the lobby, for the next garage.</summary>
    public Simulation.Game? Game { get; private set; }

    /// <summary>Only for the host.</summary>
    public OnlineSave? Save { get; private set; }

    /// <summary>Set by the garage at its start.</summary>
    public Lobbies Lobbies { get; set; } = null!;

    public GarageGame? Garage { get; set; }

    public string LobbyName => Session?.LobbyName ?? "";

    public IReadOnlyList<OnlinePlayer> Players => Session?.Players ?? [];

    public OnlinePlayer? Self => Session?.Self;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        _network = (SceneMultiplayer)GetTree().GetMultiplayer();

        // Guests have nothing to do with each other, everything goes through the host.
        _network.ServerRelay = false;
        _network.PeerConnected += AddPeer;
        _network.PeerDisconnected += RemovePeer;
        _network.PeerPacket += Receive;
        HMultiplayer.Ended += HandleEnd;

        // The plugin tells this every player. The real name goes another way, where it is checked.
        HMultiplayer.DisplayName = "Player";
    }

    public override void _Process(double delta)
    {
        if (Mode == OnlineMode.Guest)
        {
            Guest?.Step(delta);
            CheckGuest();
        }
    }

    // ---------- host ----------

    /// <returns>False if the lobby could not be opened, then nothing has changed.</returns>
    public async Task<bool> OpenLobby(OnlineSave save, Simulation.Game game, string lobbyName, string hostName, string? password, string version)
    {
        // An attempt to join that is still ending must not clear this lobby.
        _joining = null;

        // Before the lobby exists, so nobody can come too early.
        Host = new HostSession(game, this, version, lobbyName, hostName, password);
        bool isOpen = await Lobbies.Open(new LobbyEntry("", lobbyName, hostName, 1, game.Garage.Name, password != null, version));
        if (!isOpen)
        {
            Clear();
            save.DeleteIfEmpty();
            return false;
        }

        save.KeepBackup();
        save.Save(game);
        Start(OnlineMode.Host, game, save);
        return true;
    }

    /// <summary>After every step of the game.</summary>
    public void Step(double delta) => Host?.Step(delta);

    public void ShowGarage(string garage)
    {
        if (Mode == OnlineMode.Host)
        {
            _ = Lobbies.ShowGarage(garage);
        }
    }

    // ---------- guest ----------

    public async Task<JoinOutcome> Join(GameData data, LobbyEntry lobby, string name, string? password, string version)
    {
        // Every attempt has its own, because a canceled one can still be on its way when the next one starts.
        var attempt = new CancellationTokenSource();
        _joining = attempt;
        JoinResult result = await Lobbies.Join(lobby);
        if (result != JoinResult.Connected)
        {
            return new JoinOutcome(result);
        }

        if (_joining != attempt)
        {
            return new JoinOutcome(JoinResult.Canceled);
        }

        var guest = new GuestSession(data, this, HostPeer, version, name, password);
        Guest = guest;
        ulong end = Time.GetTicksMsec() + (ulong)(AnswerSeconds * 1000);
        while (guest.State == GuestState.Joining && Guest == guest && !attempt.IsCancellationRequested && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        if (guest.State == GuestState.Playing && Guest == guest && !attempt.IsCancellationRequested)
        {
            (_lobby, _password) = (lobby, password);
            Start(OnlineMode.Guest, guest.Game!, null);
            return new JoinOutcome(JoinResult.Connected);
        }

        await LeaveLobby();
        if (_joining == attempt)
        {
            Clear();
        }

        return new JoinOutcome(attempt.IsCancellationRequested ? JoinResult.Canceled : JoinResult.Unreachable, guest.Refusal);
    }

    public void CancelJoining()
    {
        _joining?.Cancel();
        _ = Lobbies.Leave();
    }

    // ---------- leaving ----------

    /// <summary>Back into the own garage. The host closes the lobby for everybody.</summary>
    public async Task Leave()
    {
        if (await Disconnect())
        {
            GoHome(null);
        }
    }

    /// <summary>Before the end of the game, so nobody has to wait for a lobby that is already gone.</summary>
    /// <returns>False if it is already on its way.</returns>
    public async Task<bool> Disconnect()
    {
        if (Mode == OnlineMode.Solo || _isLeaving)
        {
            return false;
        }

        _isLeaving = true;
        Garage?.Save();
        if (Host is { } host && host.Players.Count > 1)
        {
            host.Close();
            await Wait(0.3);
        }

        await LeaveLobby();
        return true;
    }

    public void Send(long peer, byte[] message)
    {
        foreach (byte[] packet in PacketStream.Split(message))
        {
            if (!HMultiplayer.IsActive() || (peer != HostPeer && !_streams.ContainsKey(peer)))
            {
                return;
            }

            _network.SendBytes(packet, (int)peer, MultiplayerPeer.TransferModeEnum.Reliable);
        }
    }

    /// <summary>The other side normally leaves by itself after the last message. If not, it has to go.</summary>
    public async void Disconnect(long peer)
    {
        string userId = Lobbies.GetUserId(peer);
        await Wait(GoodbyeSeconds);
        if (!_streams.ContainsKey(peer) || Host == null)
        {
            return;
        }

        _network.DisconnectPeer((int)peer);
        await Lobbies.Remove(userId);
    }

    private void Start(OnlineMode mode, Simulation.Game game, OnlineSave? save)
    {
        // The own garage is saved now and stands still until the player is back.
        Garage?.Save();
        (Mode, Game, Save) = (mode, game, save);
        Garage?.Rebuild();
    }

    private void GoHome(OnlineNotice? notice)
    {
        Clear();
        Notice = notice;
        Garage?.Rebuild();
    }

    /// <summary>For the first garage after an unexpected end.</summary>
    public OnlineNotice? Notice { get; set; }

    private void Clear()
    {
        (Mode, Host, Guest, Game, Save) = (OnlineMode.Solo, null, null, null, null);
        _isLeaving = false;
        _streams.Clear();
    }

    /// <summary>Epic can take long to answer, nobody should wait for that.</summary>
    private async Task LeaveLobby() => await Task.WhenAny(Lobbies.Leave(), Wait(LeaveSeconds));

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    // ---------- network ----------

    private void AddPeer(long peer)
    {
        _streams[peer] = new PacketStream(Host != null ? OnlineMessage.LongestFromGuest + 1 : OnlineMessage.LongestFromHost + 1);
        Host?.Connect(peer, Lobbies.GetUserId(peer));
    }

    private void RemovePeer(long peer)
    {
        _streams.Remove(peer);
        Host?.Disconnect(peer);
    }

    private void Receive(long peer, byte[] packet)
    {
        if (!_streams.TryGetValue(peer, out PacketStream? stream))
        {
            return;
        }

        try
        {
            if (stream.Add(packet) is not { } message)
            {
                return;
            }

            if (Host != null)
            {
                Host.Receive(peer, message);
            }
            else if (peer == HostPeer)
            {
                Guest?.Receive(message);
                CheckGuest();
            }
        }
        catch (Exception exception) when (exception is InvalidDataException || Host != null)
        {
            // For the host no mistake in the message of a guest may be worse than losing this guest.
            GD.PushWarning($"Player {peer} sends wrong data: {exception.Message}");
            _network.DisconnectPeer((int)peer);
        }
    }

    private void CheckGuest()
    {
        if (Mode == OnlineMode.Guest && !_isLeaving && Guest!.State != GuestState.Playing)
        {
            EndAsGuest(Guest.State switch
            {
                GuestState.Removed => OnlineEnd.Removed,
                GuestState.Closed => OnlineEnd.Closed,
                _ => OnlineEnd.Lost,
            });
        }
    }

    /// <summary>The plugin says that the connection is over, for whatever reason.</summary>
    private void HandleEnd(HMultiplayer.EndReason reason)
    {
        if (_isLeaving || reason == HMultiplayer.EndReason.Left)
        {
            return;
        }

        if (Mode == OnlineMode.Guest)
        {
            EndAsGuest(reason == HMultiplayer.EndReason.Kicked ? OnlineEnd.Removed : OnlineEnd.Lost);
        }
        else if (Mode == OnlineMode.Host)
        {
            Garage?.Save();
            GoHome(new OnlineNotice(OnlineEnd.LostAsHost, "", null, null));
        }
        else
        {
            // Still joining, the loop there notices it.
            Guest = null;
        }
    }

    private async void EndAsGuest(OnlineEnd end)
    {
        _isLeaving = true;
        string hostName = Guest?.Host?.Name ?? "The host";
        await LeaveLobby();
        GoHome(new OnlineNotice(end, hostName, _lobby, _password));
    }
}
