using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Where the player finds the things to use. The room decides where its furniture stands.</summary>
public static class GaragePlaces
{
    public static readonly Vector3 PlayerStart = new(0.35f, 0.02f, -0.6f);

    /// <summary>Where the package lies after its way through the hatch.</summary>
    public static Vector3 Package => GarageRoom.HatchPlace.Origin;

    /// <summary>Middle of the lower edge of the hatch in the garage door.</summary>
    public static Vector3 Hatch => new(GarageRoom.HatchPlace.Origin.X, 0.10f, 3.45f);

    public static Vector3 FuseBox => GarageRoom.FuseBoxPlace.Origin;

    /// <summary>Middle of the bottom of a PC.</summary>
    public static Transform3D GetPc(int index) => GarageRoom.PlaceOfPc(index);

    /// <summary>
    /// How far a PC turns until its open side (-X) faces the room. On the desk the front faces the room,
    /// on the benches it is already the side.
    /// </summary>
    public static float GetOpenYaw(int index)
    {
        Vector3 openSide = -GetPc(index).Basis.X;
        Vector3 toRoom = index == 0 ? Vector3.Back : new Vector3(-Mathf.Sign(GetPc(index).Origin.X), 0, 0);
        return openSide.SignedAngleTo(toRoom, Vector3.Up);
    }
}
