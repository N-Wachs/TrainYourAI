using System.Text.Json;
using Godot;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game.Garage;

/// <summary>Reads the data of the game and keeps the save game, the one before it as a backup.</summary>
public sealed class SaveStore
{
    private readonly string _folder;
    private readonly string _path;
    private readonly string _backupPath;
    private bool _hasOldVersion;

    /// <param name="folder">For example "user://". Self tests use their own folder.</param>
    public SaveStore(string folder)
    {
        string realFolder = ProjectSettings.GlobalizePath(folder);
        _folder = realFolder;
        _path = Path.Combine(realFolder, "savegame.json");
        _backupPath = Path.Combine(realFolder, "savegame_backup.json");
    }

    public string SavePath => _path;

    /// <summary>Something the player should know after loading, null if all is fine.</summary>
    public string? Problem { get; private set; }

    /// <summary>Godot reads the files, so it also works when they are packed into the exported game.</summary>
    public static GameData LoadData() => GameData.Load(file =>
    {
        string path = "res://data/" + file;
        return Godot.FileAccess.FileExists(path) ? Godot.FileAccess.GetFileAsString(path) : null;
    });

    /// <summary>What every version of the game brought. Its first entry is the version of this game.</summary>
    public static UpdateLog LoadUpdateLog() => UpdateLog.Load(Godot.FileAccess.GetFileAsString("res://data/update_log.json"));

    /// <summary>The save game, otherwise the backup, otherwise a new game. A broken file is kept aside.</summary>
    public Simulation.Game LoadOrCreate(GameData data)
    {
        foreach (string path in new[] { _path, _backupPath })
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                if (IsOldVersion(path))
                {
                    KeepOldVersion(path);
                    Problem = "New version of the game, the old save game is kept as a file";
                    continue;
                }

                Simulation.Game game = Simulation.Game.Load(data, File.ReadAllText(path));
                CheckState(game);
                return game;
            }
            catch (Exception exception)
            {
                GD.PushWarning($"Save game {path} cannot be read: {exception.Message}");
                Problem = "The save game was broken, loaded the backup";
                KeepBrokenFile(path);
            }
        }

        if (Problem != null && !_hasOldVersion)
        {
            Problem = "The save game was broken, started a new game";
        }

        return new Simulation.Game(data);
    }

    public bool Save(Simulation.Game game)
    {
        try
        {
            // Written completely before the old one is touched, so a crash in between never loses the game.
            string newPath = _path + ".new";
            Directory.CreateDirectory(_folder);
            File.WriteAllText(newPath, game.Save());
            if (File.Exists(_path))
            {
                File.Move(_path, _backupPath, true);
            }

            File.Move(newPath, _path, true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Saving failed: {exception.Message}");
            return false;
        }
    }

    public void Delete()
    {
        if (!Directory.Exists(_folder))
        {
            return;
        }

        File.Delete(_path);
        File.Delete(_backupPath);
    }

    /// <summary>Uses everything once that a broken file could make impossible.</summary>
    private static void CheckState(Simulation.Game game)
    {
        if (game.State.Pcs.Count == 0 || game.State.DatasetIds.Count == 0 || game.State.Tokenizers.Count == 0)
        {
            throw new InvalidDataException("important parts are missing");
        }

        foreach (var part in game.State.Pcs.SelectMany(pc => pc.AllParts).Concat(game.State.Inventory).Concat(game.State.Package))
        {
            game.Parts.Get(part);
        }

        game.GetNextGoal();
        _ = game.UsedWatts + game.FuseWatts + game.Temperature + game.Income;
    }

    private static bool IsOldVersion(string path)
    {
        using JsonDocument save = JsonDocument.Parse(File.ReadAllText(path));
        return save.RootElement.TryGetProperty(nameof(GameState.Version), out JsonElement version) && version.GetInt32() < GameState.CurrentVersion;
    }

    /// <summary>savegame.json becomes savegame_v1.json. Never overwrites a file that is already kept.</summary>
    private void KeepOldVersion(string path)
    {
        _hasOldVersion = true;
        string kept = Path.ChangeExtension(path, null) + "_v1.json";
        File.Move(path, File.Exists(kept) ? Path.ChangeExtension(path, null) + $"_v1_{DateTime.Now:yyyyMMdd_HHmmss}.json" : kept);
    }

    private static void KeepBrokenFile(string path)
    {
        try
        {
            File.Move(path, Path.ChangeExtension(path, $".broken_{DateTime.Now:yyyyMMdd_HHmmss}.json"), true);
        }
        catch (IOException exception)
        {
            GD.PushWarning($"Broken save game stays where it is: {exception.Message}");
        }
    }
}
