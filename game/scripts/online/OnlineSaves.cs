using System.Text.Json;
using Godot;
using TrainYourAI.Game.Garage;

namespace TrainYourAI.Game.Online;

/// <summary>What the list of saves shows without loading the games.</summary>
public sealed record SaveInfo(string Name, DateTime LastPlayed, double Money, string Garage);

/// <summary>One online save: a folder with the save game, its description and a copy from before the last lobby.</summary>
public sealed class OnlineSave
{
    private const string InfoFile = "info.json";
    private const string GameFile = "savegame.json";

    private readonly string _folder;
    private readonly string _backup;

    public OnlineSave(string folder, string name)
    {
        _folder = folder;
        _backup = Path.Combine(folder, "backup");
        Store = new SaveStore(folder);
        Info = ReadInfo(folder) ?? new SaveInfo(name, File.GetLastWriteTime(Store.SavePath), 0, "");
    }

    public SaveStore Store { get; }

    public SaveInfo Info { get; private set; }

    /// <summary>When the backup was played last. Null if there is none.</summary>
    public DateTime? BackupTime => File.Exists(Path.Combine(_backup, GameFile)) ? ReadInfo(_backup)?.LastPlayed : null;

    public bool Save(Simulation.Game game)
    {
        Info = Info with { LastPlayed = DateTime.Now, Money = game.State.Money, Garage = game.Garage.Name };
        return Store.Save(game) && WriteInfo();
    }

    public void Rename(string name)
    {
        Info = Info with { Name = name };
        WriteInfo();
    }

    /// <summary>Before a lobby is opened. If strangers ruin everything, the host can go back to this.</summary>
    public void KeepBackup()
    {
        if (!File.Exists(Store.SavePath))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_backup);
            File.Copy(Store.SavePath, Path.Combine(_backup, GameFile), true);
            File.WriteAllText(Path.Combine(_backup, InfoFile), JsonSerializer.Serialize(Info));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The backup of the online save failed: {exception.Message}");
        }
    }

    public void RestoreBackup()
    {
        if (ReadInfo(_backup) is not { } info)
        {
            return;
        }

        // The automatic copy of the store is newer than the backup, it must not come back.
        string newPath = Store.SavePath + ".new";
        File.Copy(Path.Combine(_backup, GameFile), newPath, true);
        Store.Delete();
        File.Move(newPath, Store.SavePath, true);
        Info = info with { Name = Info.Name };
        WriteInfo();
    }

    public void Delete() => Directory.Delete(_folder, true);

    /// <summary>A new save whose lobby could not be opened has nothing in it.</summary>
    public void DeleteIfEmpty()
    {
        if (Directory.Exists(_folder) && !Directory.EnumerateFileSystemEntries(_folder).Any())
        {
            Directory.Delete(_folder);
        }
    }

    private bool WriteInfo()
    {
        try
        {
            File.WriteAllText(Path.Combine(_folder, InfoFile), JsonSerializer.Serialize(Info));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The description of the online save cannot be written: {exception.Message}");
            return false;
        }
    }

    private static SaveInfo? ReadInfo(string folder)
    {
        string path = Path.Combine(folder, InfoFile);
        try
        {
            return File.Exists(path) && JsonSerializer.Deserialize<SaveInfo>(File.ReadAllText(path)) is { Name: not null, Garage: not null } info ? info : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            GD.PushWarning($"The description of an online save cannot be read: {exception.Message}");
            return null;
        }
    }
}

/// <summary>All online saves of this PC, completely apart from the solo game.</summary>
public sealed class OnlineSaves(string folder)
{
    private const string UnknownName = "Online garage";

    private readonly string _folder = ProjectSettings.GlobalizePath(folder);

    /// <summary>The one that was played last comes first.</summary>
    public IReadOnlyList<OnlineSave> Load()
    {
        if (!Directory.Exists(_folder))
        {
            return [];
        }

        return [.. Directory.GetDirectories(_folder)
            .Where(path => Directory.EnumerateFiles(path, "savegame*.json").Any())
            .Select(path => new OnlineSave(path, UnknownName))
            .OrderByDescending(save => save.Info.LastPlayed)];
    }

    public OnlineSave Create(string name)
    {
        string path = Path.Combine(_folder, $"{DateTime.Now:yyyyMMdd_HHmmss}");
        for (int number = 2; Directory.Exists(path); number++)
        {
            path = Path.Combine(_folder, $"{DateTime.Now:yyyyMMdd_HHmmss}_{number}");
        }

        return new OnlineSave(path, name);
    }
}
