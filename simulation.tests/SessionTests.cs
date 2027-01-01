using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Joining, playing and leaving a lobby, with a network that only exists in the memory.</summary>
public class SessionTests
{
    private const string Version = "1.5.0";

    private readonly Game _game = TestGames.Create();

    [Fact]
    public void AGuestJoinsAndPlays()
    {
        var network = new Network(_game);
        List<string> joined = [];
        network.Host.PlayerJoined += player => joined.Add(player.Name);
        GuestSession toni = network.Join("Toni");

        Assert.Equal(GuestState.Playing, toni.State);
        Assert.Equal("Garage", toni.LobbyName);
        Assert.Equal(["Niklas", "Toni"], toni.Players.Select(player => player.Name));
        Assert.Equal(("Toni", 1), (toni.Self!.Name, toni.Self.Number));
        Assert.Equal("Niklas", toni.Host!.Name);
        Assert.Equal(["Toni"], joined);

        _game.State.Money = 100_000;
        network.Run(0.5);
        Assert.Equal(100_000, toni.Game!.State.Money);
        Assert.True(toni.Game.Buy(new PartId(PartKinds.Ram, 0, 0)));
        network.Run(0.1);
        Assert.Single(_game.State.Orders);
        Assert.Single(toni.Game.State.Orders);
        network.Run(15);
        Assert.Equal(GuestState.Playing, toni.State);
        Assert.Equal(_game.State.Money, toni.Game.State.Money);
    }

    [Fact]
    public void TheOthersHearWhoComesAndGoes()
    {
        var network = new Network(_game);
        GuestSession toni = network.Join("Toni");
        List<string> heard = [];
        toni.PlayerJoined += player => heard.Add($"+{player.Name}");
        toni.PlayerLeft += player => heard.Add($"-{player.Name}");
        GuestSession kim = network.Join("Kim");
        Assert.Equal(3, toni.Players.Count);
        network.Leave(kim);
        network.Run(0.5);

        Assert.Equal(["+Kim", "-Kim"], heard);
        Assert.Equal(2, network.Host.Players.Count);

        // A number is never used again, otherwise late messages could mean somebody else.
        Assert.Equal(3, network.Join("Kim").Self!.Number);
    }

    [Fact]
    public void EverybodyHasAnotherColorAndAFifthPlayerDoesNotFit()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var network = new Network(TestGames.Create(), seed: seed);
            GuestSession[] guests = [network.Join("Toni"), network.Join("Toni"), network.Join("Toni")];
            Assert.All(guests, guest => Assert.Equal(GuestState.Playing, guest.State));
            Assert.Equal(4, network.Host.Players.Select(player => player.Color).Distinct().Count());
            GuestSession late = network.Join("Late");
            Assert.Equal((GuestState.Refused, RefusalReason.Full), (late.State, late.Refusal!.Reason));

            PlayerColor free = guests[1].Self!.Color;
            network.Leave(guests[1]);
            Assert.Equal(free, network.Join("Late").Self!.Color);
        }
    }

    [Fact]
    public void AWrongPasswordHasThreeAttempts()
    {
        var network = new Network(_game, "secret");
        Assert.Equal(2, network.Join("Toni", "wrong", "toni").Refusal!.AttemptsLeft);
        Assert.Equal(1, network.Join("Toni", null, "toni").Refusal!.AttemptsLeft);
        Assert.Equal(GuestState.Playing, network.Join("Kim", "secret", "kim").State);

        // The right one starts the count again.
        GuestSession toni = network.Join("Toni", "secret", "toni");
        Assert.Equal(GuestState.Playing, toni.State);
        network.Leave(toni);
        network.Join("Toni", "1", "toni");
        network.Join("Toni", "2", "toni");
        Assert.Equal((RefusalReason.WrongPassword, 0), (network.Join("Toni", "3", "toni").Refusal!.Reason, 0));
        Assert.Equal(RefusalReason.TooManyAttempts, network.Join("Toni", "secret", "toni").Refusal!.Reason);
    }

    [Fact]
    public void ARemovedPlayerCannotComeBack()
    {
        var network = new Network(_game);
        GuestSession toni = network.Join("Toni", null, "toni");
        network.Host.Remove(toni.Self!.Number);
        network.Run(0.1);
        Assert.Equal(GuestState.Removed, toni.State);
        Assert.Single(network.Host.Players);
        Assert.Equal(RefusalReason.Removed, network.Join("Other", null, "toni").Refusal!.Reason);
        Assert.Equal(GuestState.Playing, network.Join("Toni", null, "kim").State);
    }

    [Fact]
    public void AnotherVersionOrABadNameIsRefused()
    {
        var network = new Network(_game);
        Assert.Equal(RefusalReason.OtherVersion, network.Join("Toni", version: "1.5.1").Refusal!.Reason);
        Assert.Equal(RefusalReason.BadName, network.Join("\u202e\n \u200b").Refusal!.Reason);
        Assert.Equal("To ni", network.Join(" To\u202e \n ni ").Self!.Name);
    }

    [Fact]
    public void ClosingTellsEverybody()
    {
        var network = new Network(_game);
        GuestSession[] guests = [network.Join("Toni"), network.Join("Kim")];
        network.Host.Close();
        network.Run(0.1);
        Assert.All(guests, guest => Assert.Equal(GuestState.Closed, guest.State));
    }

    [Fact]
    public void WhoeverComesTooLateHearsWhy()
    {
        var network = new Network(_game);
        GuestSession toni = network.Join("Toni");
        List<string> refusals = [];
        toni.CommandRefused += refusals.Add;
        var ram = new PartId(PartKinds.Ram, 0, 0);
        _game.State.Money = _game.Parts.Get(ram).Price * 1.5;
        network.Run(0.5);

        // Both buy at the same moment, the money is only enough for one.
        Assert.True(_game.Buy(ram));
        Assert.True(toni.Game!.Buy(ram));
        network.Run(0.5);
        Assert.Equal(["Not enough money"], refusals);
        Assert.Single(_game.State.Orders);
        Assert.Single(toni.Game.State.Orders);
    }

    [Fact]
    public void ABrokenCopyIsRepaired()
    {
        var network = new Network(_game);
        GuestSession toni = network.Join("Toni");
        toni.Game!.State.Money = -5;
        toni.Game.State.Inventory.Add(new PartId(PartKinds.Ram, 0, 0));
        network.Run(15);
        Assert.Equal(_game.State.Money, toni.Game.State.Money);
        Assert.Empty(toni.Game.State.Inventory);
        Assert.Equal(GuestState.Playing, toni.State);
    }

    [Fact]
    public void WhoeverSendsRubbishIsThrownOut()
    {
        foreach (byte[] rubbish in new byte[][] { [], [0], [0, 1, 2], [1, 1, 2], [9, 9], new StateRequest().Write(), new Goodbye(true).Write() })
        {
            var network = new Network(_game);
            long peer = network.Connect("bad");
            network.Host.Receive(peer, rubbish);
            Assert.Contains(peer, network.Ended);
            Assert.Single(network.Host.Players);
        }
    }

    [Fact]
    public void WhoeverSaysNothingIsThrownOut()
    {
        var network = new Network(_game);
        long peer = network.Connect("quiet");
        network.Run(9);
        Assert.DoesNotContain(peer, network.Ended);
        network.Run(2);
        Assert.Contains(peer, network.Ended);
    }

    [Fact]
    public void ACrashIsNoticedOnBothSides()
    {
        var network = new Network(_game);
        GuestSession toni = network.Join("Toni");
        GuestSession kim = network.Join("Kim");
        network.Freeze(kim);
        network.Run(25);
        Assert.Equal(3, network.Host.Players.Count);
        network.Run(10);
        Assert.Equal(["Niklas", "Toni"], network.Host.Players.Select(player => player.Name));
        Assert.Equal(GuestState.Playing, toni.State);

        for (int i = 0; i < 11 * 60; i++)
        {
            toni.Step(1 / 60d);
        }

        Assert.Equal(GuestState.Playing, toni.State);
        for (int i = 0; i < 2 * 60; i++)
        {
            toni.Step(1 / 60d);
        }

        Assert.Equal(GuestState.Silent, toni.State);
    }

    [Fact]
    public void AFloodOfCommandsIsLimited()
    {
        var network = new Network(_game);
        GuestSession toni = network.Join("Toni");
        _game.State.Money = 1e9;
        for (int i = 0; i < 2000; i++)
        {
            network.Host.Receive(toni.Self!.Number, new CommandMessage(new BuyPart(new PartId(PartKinds.Ram, 0, 0))).Write());
        }

        Assert.InRange(_game.State.Orders.Count, 1, 200);
    }

    // ---------- messages and packets ----------

    [Fact]
    public void ASmallMessageCannotBecomeHuge()
    {
        byte[] bytes = new Hello(Version, new string('a', 1_000_000), null).Write();
        Assert.True(bytes.Length < OnlineMessage.LongestFromGuest * 2);
        Assert.Null(OnlineMessage.Read(bytes, OnlineMessage.LongestFromGuest));
        Assert.IsType<Hello>(OnlineMessage.Read(bytes, OnlineMessage.LongestFromHost));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(PacketStream.PacketSize - 5)]
    [InlineData(PacketStream.PacketSize - 4)]
    [InlineData(PacketStream.PacketSize - 3)]
    [InlineData(PacketStream.PacketSize)]
    [InlineData(300_000)]
    public void PacketsBecomeTheSameMessage(int length)
    {
        var message = new byte[length];
        new Random(length).NextBytes(message);
        var stream = new PacketStream(1_000_000);
        for (int round = 0; round < 2; round++)
        {
            byte[][] packets = [.. PacketStream.Split(message)];
            Assert.All(packets, packet => Assert.InRange(packet.Length, 1, PacketStream.PacketSize));
            Assert.All(packets[..^1], packet => Assert.Null(stream.Add(packet)));
            Assert.Equal(message, stream.Add(packets[^1]));
        }
    }

    [Fact]
    public void WrongPacketsAreRefused()
    {
        Assert.Throws<InvalidDataException>(() => new PacketStream(100).Add([1, 0]));
        Assert.Throws<InvalidDataException>(() => new PacketStream(100).Add([0, 0, 0, 0]));
        Assert.Throws<InvalidDataException>(() => new PacketStream(100).Add([255, 255, 255, 255]));
        Assert.Throws<InvalidDataException>(() => new PacketStream(100).Add([101, 0, 0, 0]));
        Assert.Throws<InvalidDataException>(() => new PacketStream(100).Add([1, 0, 0, 0, 5, 6]));
    }

    [Theory]
    [InlineData("Toni", true)]
    [InlineData("Jörg 2", true)]
    [InlineData("A", false)]
    [InlineData(" Toni", false)]
    [InlineData("To\nni", false)]
    [InlineData("ABCDEFGHIJKLMNOPQ", false)]
    public void NamesHaveRules(string name, bool isRight) => Assert.Equal(isRight, OnlineRules.IsName(name));

    /// <summary>Carries the messages between one host and several guests, always as packets.</summary>
    private sealed class Network : IOnlineLink
    {
        private const double StepSeconds = 1 / 60d;

        private readonly Game _game;
        private readonly Dictionary<long, GuestSession> _guests = [];
        private readonly Dictionary<long, PacketStream> _toGuests = [];
        private readonly Queue<(long Peer, byte[] Message)> _waiting = [];
        private long _lastPeer;

        public Network(Game game, string? password = null, int seed = 1)
        {
            _game = game;
            Host = new HostSession(game, this, Version, "Garage", "Niklas", password, new Random(seed));
        }

        public HostSession Host { get; }

        public HashSet<long> Ended { get; } = [];

        public long Connect(string userId)
        {
            Host.Connect(++_lastPeer, userId);
            return _lastPeer;
        }

        public GuestSession Join(string name, string? password = null, string? userId = null, string version = Version)
        {
            long peer = Connect(userId ?? $"user {_lastPeer}");
            var link = new GuestLink(Host, peer);
            var guest = new GuestSession(_game.Data, link, 0, version, name, password);
            _guests[peer] = guest;
            _toGuests[peer] = new PacketStream(OnlineMessage.LongestFromHost);
            link.Open();
            Deliver();
            return guest;
        }

        public void Leave(GuestSession guest)
        {
            long peer = _guests.First(entry => entry.Value == guest).Key;
            _guests.Remove(peer);
            Host.Disconnect(peer);
            Deliver();
        }

        /// <summary>This guest does not react any more, but the connection is still there.</summary>
        public void Freeze(GuestSession guest) => _guests.Remove(_guests.First(entry => entry.Value == guest).Key);

        public void Run(double seconds)
        {
            for (double time = 0; time < seconds; time += StepSeconds)
            {
                _game.Step(StepSeconds);
                Host.Step(StepSeconds);
                foreach (GuestSession guest in _guests.Values)
                {
                    guest.Step(StepSeconds);
                }

                Deliver();
            }
        }

        public void Send(long peer, byte[] message) => _waiting.Enqueue((peer, message));

        public void Disconnect(long peer) => Ended.Add(peer);

        private void Deliver()
        {
            while (_waiting.TryDequeue(out (long Peer, byte[] Message) next))
            {
                foreach (byte[] packet in PacketStream.Split(next.Message))
                {
                    if (_toGuests.TryGetValue(next.Peer, out PacketStream? stream) && stream.Add(packet) is { } message
                        && _guests.TryGetValue(next.Peer, out GuestSession? guest))
                    {
                        guest.Receive(message);
                    }
                }
            }

            foreach (long peer in Ended)
            {
                Host.Disconnect(peer);
            }
        }
    }

    /// <summary>The first message is sent while the session is still being created, so it has to wait.</summary>
    private sealed class GuestLink(HostSession host, long peer) : IOnlineLink
    {
        private readonly List<byte[]> _early = [];
        private bool _isOpen;

        public void Open()
        {
            _isOpen = true;
            _early.ForEach(message => host.Receive(peer, message));
        }

        public void Send(long to, byte[] message)
        {
            if (_isOpen)
            {
                host.Receive(peer, message);
            }
            else
            {
                _early.Add(message);
            }
        }

        public void Disconnect(long to)
        {
        }
    }
}
