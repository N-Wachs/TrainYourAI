using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Online;

/// <summary>
/// The lobby as the player of this game sees it, no matter who the host is. What the player does here happens at once for the
/// host. A guest only asks for it: the answer comes later, as <see cref="PackageChanged"/>, as a change of the plan or the game,
/// or as <see cref="GuestSession.CommandRefused"/>.
/// </summary>
public interface ILobbySession
{
    event Action<OnlinePlayer>? PlayerJoined;

    event Action<OnlinePlayer>? PlayerLeft;

    /// <summary>The package is somewhere else now. Also comes if this player wanted to take it and could not.</summary>
    event Action? PackageChanged;

    string LobbyName { get; }

    /// <summary>The host first, then the guests in the order in which they came.</summary>
    IReadOnlyList<OnlinePlayer> Players { get; }

    /// <summary>Null while joining.</summary>
    OnlinePlayer? Self { get; }

    /// <summary>By the numbers of the players. Only for the host the own one is among them.</summary>
    IReadOnlyDictionary<int, Presence> Presences { get; }

    PackageState Package { get; }

    /// <summary>What all players choose together for the next training. Null while joining.</summary>
    TrainingPlan? Plan { get; }

    /// <summary>Where this player is now. The caller decides how often.</summary>
    void SendPresence(Presence presence);

    /// <returns>False if it is not possible, for example because another player holds this slider.</returns>
    bool EditPlan(PlanEdit edit);

    void TakePackage();

    void PutPackage(Spot place);

    /// <summary>As soon as the last player has left this machine it is switched on.</summary>
    void StartAfterwards(int machine);
}
