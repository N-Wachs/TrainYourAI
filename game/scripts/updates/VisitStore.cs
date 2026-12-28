using System.Text.Json;
using Godot;

namespace TrainYourAI.Game.Updates;

/// <summary>The version the player has played last, and when.</summary>
public sealed record Visit(Version Version, DateOnly Date);

/// <summary>Remembers the last visit, so the player only sees what is new since then.</summary>
public sealed class VisitStore
{
    /// <summary>This version did not remember visits yet.</summary>
    private static readonly Version FirstVersion = new(1, 0, 0);

    private readonly string _path;

    /// <summary>Has to be created before the save game is loaded, because loading can move the save game.</summary>
    public VisitStore(string folder, string savePath)
    {
        _path = Path.Combine(ProjectSettings.GlobalizePath(folder), "visit.json");
        LastVisit = Read() ?? (File.Exists(savePath) ? new Visit(FirstVersion, DateOnly.FromDateTime(File.GetLastWriteTime(savePath))) : null);
    }

    /// <summary>Null if this is the first start of the game.</summary>
    public Visit? LastVisit { get; }

    public void Save(Version version)
    {
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(new Visit(version, DateOnly.FromDateTime(DateTime.Now))));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The visit cannot be saved: {exception.Message}");
        }
    }

    private Visit? Read()
    {
        try
        {
            Visit? visit = File.Exists(_path) ? JsonSerializer.Deserialize<Visit>(File.ReadAllText(_path)) : null;
            return visit?.Version == null ? null : visit;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The last visit cannot be read: {exception.Message}");
            return null;
        }
    }
}
