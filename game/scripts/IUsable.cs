namespace TrainYourAI.Game;

/// <summary>An object in the garage that the player can use with E. Belongs on the collision body.</summary>
public interface IUsable
{
    /// <summary>What E does, for example "Use PC". Null if E does nothing at the moment.</summary>
    string? UseHint { get; }

    void Use();

    /// <summary>Something to know about the object while E does nothing.</summary>
    string? Info => null;

    /// <summary>What F does, null if it does nothing.</summary>
    string? SecondHint => null;

    void UseSecond()
    {
    }
}
