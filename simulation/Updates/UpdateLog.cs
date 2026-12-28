using System.Text.Json;

namespace TrainYourAI.Simulation.Updates;

public sealed record UpdateFeature(string Name, string Text);

/// <summary>What one version of the game brought.</summary>
public sealed record UpdateEntry(Version Version, DateOnly Date, string Title, IReadOnlyList<UpdateFeature> Features);

/// <summary>All versions of the game, the newest first. The first entry is the version of the game itself.</summary>
public sealed class UpdateLog
{
    private UpdateLog(IReadOnlyList<UpdateEntry> entries)
    {
        Entries = entries;
    }

    public IReadOnlyList<UpdateEntry> Entries { get; }

    public Version Current => Entries[0].Version;

    public static UpdateLog Load(string json)
    {
        List<UpdateEntry> entries = JsonSerializer.Deserialize<List<UpdateEntry>>(json, JsonSerializerOptions.Web) ?? [];
        if (entries.Count == 0)
        {
            throw new InvalidDataException("The update log has no entry");
        }

        return new UpdateLog(entries);
    }

    /// <summary>
    /// The version decides and not the date: who played yesterday and installs an update of last week today
    /// would never see its features otherwise.
    /// </summary>
    public IReadOnlyList<UpdateEntry> GetNewSince(Version lastPlayed) => [.. Entries.Where(entry => entry.Version > lastPlayed)];
}
