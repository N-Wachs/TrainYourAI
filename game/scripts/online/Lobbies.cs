using EOSG;

namespace TrainYourAI.Game.Online;

/// <summary>One line in the list of lobbies.</summary>
/// <param name="Id">What is needed for joining.</param>
public sealed record LobbyEntry(string Id, string Name, string Host, int Players, string Garage, bool IsLocked, string Version);

public enum JoinResult
{
    Connected,
    Canceled,
    Full,
    Unreachable,
}

/// <summary>Where lobbies are found and opened. The connection itself always comes from the plugin.</summary>
public abstract class Lobbies
{
    /// <summary>False if this build cannot play online at all.</summary>
    public abstract bool IsAvailable { get; }

    /// <summary>Has to work before everything else. Can be called again at any time.</summary>
    public abstract Task<bool> Connect();

    /// <summary>All lobbies, also full ones and those of other versions. Null if the search failed.</summary>
    public abstract Task<IReadOnlyList<LobbyEntry>?> Search();

    /// <param name="entry">What the others see in the list. The id is not known yet.</param>
    public abstract Task<bool> Open(LobbyEntry entry);

    public abstract Task<JoinResult> Join(LobbyEntry entry);

    /// <summary>The garage in the list of the others.</summary>
    public abstract Task ShowGarage(string garage);

    /// <summary>The same for the same person in every connection, and nobody can choose it.</summary>
    public abstract string GetUserId(long peer);

    /// <summary>Takes the place in the lobby away.</summary>
    public abstract Task Remove(string userId);

    /// <summary>Leaves or closes the lobby, or stops the attempt to join one.</summary>
    public virtual Task Leave() => HMultiplayer.LeaveAsync();
}
