namespace TrainYourAI.Game.Garage;

/// <summary>Collision layers.</summary>
public static class Layers
{
    /// <summary>Stops the player and can be used.</summary>
    public const uint Solid = 1;

    /// <summary>Parts inside a PC, only for the mouse while it is open.</summary>
    public const uint Parts = 2;

    /// <summary>Can be used, but the player walks through it.</summary>
    public const uint Usable = 4;
}
