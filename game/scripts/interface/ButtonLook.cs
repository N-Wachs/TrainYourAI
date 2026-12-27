namespace TrainYourAI.Game;

public enum ButtonLook
{
    Normal,
    Main,
    /// <summary>No surface until the mouse is over it.</summary>
    Quiet,
    /// <summary>The same for the large buttons of the dock.</summary>
    Dock,
    Gold,
    Danger,
    /// <summary>A large surface with own content, directly on the background.</summary>
    Card,
    /// <summary>The same on top of a panel.</summary>
    RaisedCard,
    FieldCard,
}
