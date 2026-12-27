using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>The fuse box beside the garage door as an object to use.</summary>
public partial class FuseBox(Simulation.Game game) : StaticBody3D, IUsable
{
    public FuseBox() : this(null!)
    {
    }

    public event Action? Flipped;

    public string? UseHint => game.State.IsFuseTripped ? "Flip the switch" : null;

    public string? Info => FormattableString.Invariant($"Fuse box: {game.UsedWatts:0} of {game.FuseWatts:N0} W");

    public override void _Ready()
    {
        CollisionLayer = Layers.Usable;
        CollisionMask = 0;
        Position = GaragePlaces.FuseBox;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.44f, 0.6f, 0.3f) } });
    }

    public void Use()
    {
        if (game.State.IsFuseTripped)
        {
            Flipped?.Invoke();
        }
    }
}
