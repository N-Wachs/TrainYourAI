using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Where the player finds the things to use in the current room.</summary>
public static class GaragePlaces
{
    /// <summary>Set by GarageRoom as soon as a room is built.</summary>
    public static RoomPlan Plan { get; set; } = null!;

    public static PlayerPlan Player => Plan.Player;

    /// <summary>Where the package lies after its way through the hatch.</summary>
    public static Vector3 Package => Plan.Hatch.Package;

    /// <summary>Middle of the lower edge of the hatch in the garage door.</summary>
    public static Vector3 Hatch => Plan.Hatch.PackageStart;

    public static Vector3 FuseBox => Plan.GetPlace("Place_FuseBox").Origin;

    /// <summary>Middle of the desk top below the screen, the screen faces +Z.</summary>
    public static Transform3D Monitor => Plan.GetPlace("Place_Monitor");

    /// <summary>Middle of the bottom of a PC.</summary>
    /// <param name="index">0 for the first PC, servers do not count.</param>
    public static Transform3D GetPc(int index) => Plan.GetPlace(Plan.Pcs[index].Place);

    /// <summary>Middle of the bottom of a rack, its front faces +Z of this place.</summary>
    public static Transform3D GetRack(int index) => Plan.GetPlace(Plan.Racks[index]);

    /// <summary>How far a PC turns until its open side (-X) faces the room.</summary>
    public static float GetOpenYaw(int index) => Mathf.DegToRad(Plan.Pcs[index].OpenYawDegrees);
}
