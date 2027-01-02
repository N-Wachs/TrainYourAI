using System.Reflection;
using System.Text.Json.Serialization;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Finds what was forgotten after something new was added for the players of a lobby.</summary>
public class MessageTests
{
    private readonly Game _game = TestGames.Create();

    private static OnlineMessage[] FromGuests =>
    [
        new CommandMessage(new Unpack()), new StateRequest(), new SignOfLife(), new PresenceMessage(new Presence()), new TakePackage(),
        new PutPackage(new Spot(0, 0, 0, 0)), new PowerAfterwards(0), new EditMessage(1, new UseMachine(0)),
    ];

    /// <summary>Without the attribute a message only fails when it is sent.</summary>
    [Theory]
    [InlineData(typeof(OnlineMessage))]
    [InlineData(typeof(PlanEdit))]
    [InlineData(typeof(GameCommand))]
    public void EveryKindHasAName(Type parent)
    {
        IEnumerable<Type> kinds = parent.Assembly.GetTypes().Where(type => type.IsSubclassOf(parent) && !type.IsAbstract);
        IEnumerable<Type> named = parent.GetCustomAttributes<JsonDerivedTypeAttribute>().Select(attribute => attribute.DerivedType);
        Assert.Equal(kinds.Select(type => type.Name).Order(), named.Select(type => type.Name).Order());
    }

    /// <summary>A host throws everybody out who sends something unknown. So a new message has to be added here or below.</summary>
    [Fact]
    public void TheHostUnderstandsEveryMessageOfAGuest()
    {
        foreach (OnlineMessage message in FromGuests)
        {
            var network = new SessionTests.Network(_game);
            GuestSession toni = network.Join("Toni");
            network.Host.Receive(toni.Self!.Number, message.Write());
            Assert.True(network.Ended.Count == 0, $"{message.GetType().Name} is not handled");
        }
    }

    [Fact]
    public void AGuestUnderstandsEveryMessageOfTheHost()
    {
        var network = new SessionTests.Network(_game);
        network.Join("Toni");
        OnlineMessage[] fromHost =
        [
            new PresencesMessage([]), new PackageMessage(PackageState.AtDoor), new PlanMessage(network.Host.Plan.CreateState(), 0),
            new PlayersChanged([.. network.Host.Players]), new StateMessage(new StateSender(_game).CreateFull()), new CommandRefused("Too late"),
            new Goodbye(false),
        ];
        foreach (OnlineMessage message in fromHost)
        {
            GuestSession guest = network.Join("Kim");
            guest.Receive(message.Write());
            Assert.True(guest.State == (message is Goodbye ? GuestState.Closed : GuestState.Playing), $"{message.GetType().Name} is not handled");
            network.Leave(guest);
        }

        // These three belong to joining, SessionTests has them.
        IEnumerable<Type> tested = FromGuests.Concat(fromHost).Select(message => message.GetType()).Concat([typeof(Hello), typeof(Refused), typeof(Welcome)]);
        IEnumerable<Type> all = typeof(OnlineMessage).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(attribute => attribute.DerivedType);
        Assert.Equal(all.Select(type => type.Name).Order(), tested.Select(type => type.Name).Order());
    }

    /// <summary>
    /// Models and tokenizers are only sent again when <see cref="SharedState.GetStamp"/> differs, and the checksum would not notice a
    /// forgotten value either. So first decide whether a new value can change later. If it can, it belongs into the stamp.
    /// </summary>
    [Fact]
    public void ValuesThatChangeAreInTheStamp()
    {
        Assert.Equal(
            ["Id", "Kind", "LayerBits", "LayerSensitivity", "LettersPerToken", "Mix", "Name", "Parameters", "Quality", "Skills", "TokenizerName", "Tokens", "WasReleased"],
            typeof(AiModel).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["DatasetIds", "Id", "Name", "Tokens"], typeof(Tokenizer).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal));
    }
}
