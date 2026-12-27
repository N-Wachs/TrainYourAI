using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Lets the mouse find a part inside an open PC.</summary>
public partial class PartBody(PartView view) : StaticBody3D
{
    public PartBody() : this(null!)
    {
    }

    public PartView View { get; } = view;
}
