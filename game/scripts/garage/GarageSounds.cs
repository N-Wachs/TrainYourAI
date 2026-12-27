using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Plays the sounds of the garage. Silent if there is no sound system.</summary>
public static class GarageSounds
{
    /// <param name="place">Where it happens, null for the display.</param>
    public static void Play(string name, Node3D? place = null, float pitch = 1, float volumeDb = 0)
    {
        if (place != null && place.IsInsideTree())
        {
            Sound.Instance?.PlayAt(name, place.GlobalPosition, pitch, volumeDb);
        }
        else
        {
            Sound.Instance?.Play(name, pitch, volumeDb);
        }
    }

    public static void PlayStep() => Play($"footstep_{GD.RandRange(1, 5)}", null, 1, -10);
}
