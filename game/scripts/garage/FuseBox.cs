using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>The fuse box beside the garage door as an object to use.</summary>
public partial class FuseBox(Simulation.Game game) : StaticBody3D, IUsable
{
    public FuseBox() : this(null!)
    {
    }

    private static readonly BoxMesh Shape = new() { Size = new Vector3(0.40f, 0.56f, 0.16f) };

    public event Action? Flipped;

    public OutlineTarget Outline => new(this, Shape);

    public string? UseHint => game.State.IsFuseTripped ? "Flip the switch" : null;

    public string? Info => FormattableString.Invariant($"Fuse box: {game.UsedWatts:N0} of {game.FuseWatts:N0} W");

    public override void _Ready()
    {
        CollisionLayer = Layers.Usable;
        CollisionMask = 0;
        PlaceInRoom();
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.44f, 0.6f, 0.3f) } });
    }

    public void PlaceInRoom() => Position = GaragePlaces.FuseBox;

    public void Use()
    {
        if (game.State.IsFuseTripped)
        {
            Flipped?.Invoke();
        }
    }
}
