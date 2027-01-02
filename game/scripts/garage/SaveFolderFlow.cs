using Godot;
using TrainYourAI.Game.Online;
using TrainYourAI.Simulation.Saves;

namespace TrainYourAI.Game.Garage;

/// <summary>"Save folder" in the settings, and the question at the start if the chosen folder is not there.</summary>
public sealed class SaveFolderFlow
{
    private readonly GarageGame _garage;
    private readonly OnlineWindow _window;
    private readonly GameSettings _settings;
    private readonly string _standard;
    private readonly string _gameFolder = Path.GetDirectoryName(OS.GetExecutablePath())!;
    private bool _isMissing;

    /// <param name="standard">The folder of Godot in AppData.</param>
    public SaveFolderFlow(GarageGame garage, OnlineWindow window, GameSettings settings, string standard)
    {
        _garage = garage;
        _window = window;
        _settings = settings;
        _standard = standard;
    }

    /// <summary>Back to the pause menu.</summary>
    public event Action? Closed;

    private string Current => _settings.GetSaveFolder(_standard);

    public void Start()
    {
        List<(string, Action)> buttons = [("Choose another folder", Choose), ("Open folder", () => OS.ShellOpen(Current))];
        if (_settings.SaveFolder != "")
        {
            buttons.Add(("Use the standard folder", () => TryChange(_standard)));
        }

        buttons.Add(("Back", Close));
        _window.ShowMessage("Save folder", $"Your solo game and all online games are saved here:\n{Show(Current)}", [.. buttons], buttons.Count - 1, 560);
    }

    /// <summary>Nothing is saved until the player has decided, otherwise a new game could take the place of the real one.</summary>
    public void ShowMissing()
    {
        _isMissing = true;
        List<(string, Action)> buttons = [("Try again", _garage.Rebuild), ("Choose another folder", Choose)];
        if (_settings.SaveFolder != "")
        {
            buttons.Add(("Use the standard folder", () => TryChange(_standard)));
        }

        buttons.Add(("Quit", _garage.Quit));
        (string title, string text) = _garage.Store.IsLocked
            ? ("Your save game cannot be read", $"Another program uses it or Windows does not allow it:\n{Show(Current)}\n\nNothing was changed. Close the other program and try again.")
            : ("Your saves cannot be found", $"This folder is not there:\n{Show(Current)}\n\nIf it is on another drive, connect it and try again.");
        _window.ShowMessage(title, text, [.. buttons], 0, 560);
        _window.BlockGoingBack();
    }

    /// <summary>The player has chosen this folder. Asks before anything happens.</summary>
    public void TryChange(string folder)
    {
        folder = Path.GetFullPath(folder);
        switch (SaveFolders.Check(Current, folder, _gameFolder))
        {
            case SaveFolderProblem.Same when !_isMissing:
                Start();
                break;
            case SaveFolderProblem.Reserved:
                ShowProblem("This folder cannot be used", $"An update of the game or an online game would replace the saves in it:\n{Show(folder)}");
                break;
            case SaveFolderProblem.NotWritable:
                ShowProblem("This folder cannot be used", $"Windows does not allow the game to save here:\n{Show(folder)}");
                break;
            case var _ when SaveFolders.HasSaves(folder):
                string stay = _isMissing ? "" : $"\n\nYour current saves are not changed and stay here:\n{Show(Current)}";
                _window.ShowMessage("Use the saves in this folder?", $"There are already saves here:\n{Show(folder)}{stay}",
                    [("Use these saves", () => Use(folder)), ("Choose another folder", Choose), ("Back", GoBack)], 2, 560);
                break;
            case var _ when _isMissing:
                _window.ShowMessage("Start a new game here?", $"There are no saves in this folder:\n{Show(folder)}",
                    [("Start a new game", () => Use(folder)), ("Choose another folder", Choose), ("Back", GoBack)], 2, 560);
                break;
            default:
                _window.ShowMessage("Move your saves?", $"Your solo game and all online games move from\n{Show(Current)}\n\nto\n{Show(folder)}",
                    [("Move the saves", () => Move(folder)), ("Choose another folder", Choose), ("Back", GoBack)], 2, 560);
                break;
        }
    }

    private void Choose()
    {
        string start = SaveFolders.CanRead(Current) ? Current : _standard;
        DisplayServer.FileDialogShow("Folder for the saves of TrainYourAI", start, "", false, DisplayServer.FileDialogMode.OpenDir, [],
            Callable.From((bool isChosen, string[] paths, int _) =>
            {
                if (isChosen && paths.Length > 0 && GodotObject.IsInstanceValid(_window) && !_garage.IsRebuilding)
                {
                    TryChange(paths[0]);
                }
            }));
    }

    private void Move(string folder)
    {
        string before = Current;
        try
        {
            if (!_garage.Save())
            {
                throw new IOException("the game cannot be saved");
            }

            SaveFolders.Copy(before, folder);
        }
        catch (Exception exception) when (SaveFolders.IsFileProblem(exception))
        {
            GD.PushWarning($"The saves cannot be moved: {exception.Message}");
            ShowProblem("The saves were not moved", $"Files could not be copied, maybe the drive is full. Nothing was changed, your saves are still here:\n{Show(before)}");
            return;
        }

        if (!Remember(folder))
        {
            SaveFolders.Delete(folder);
            return;
        }

        // Only now, so that there is a complete copy at every moment.
        SaveFolders.Delete(before);
        Finish("Your saves have moved");
    }

    private void Use(string folder)
    {
        if (!_isMissing && !_garage.Save())
        {
            ShowProblem("Nothing was changed", $"Your current game cannot be saved here:\n{Show(Current)}");
            return;
        }

        if (Remember(folder))
        {
            Finish("Other save folder");
        }
    }

    private bool Remember(string folder)
    {
        string before = _settings.SaveFolder;
        _settings.SaveFolder = SaveFolders.AreSame(folder, _standard) ? "" : folder;
        if (_settings.Save())
        {
            return true;
        }

        _settings.SaveFolder = before;
        ShowProblem("Nothing was changed", "The settings of the game cannot be saved.");
        return false;
    }

    private void Finish(string title)
    {
        GarageGame.NextToast = (title, Show(Current));
        _garage.Rebuild();
    }

    private void ShowProblem(string title, string text) => _window.ShowMessage(title, text, [("Choose another folder", Choose), ("Back", GoBack)], 1, 560);

    private void GoBack()
    {
        if (_isMissing)
        {
            ShowMissing();
        }
        else
        {
            Start();
        }
    }

    private void Close()
    {
        _window.Close();
        Closed?.Invoke();
    }

    /// <summary>With invisible characters, so that a long path is only cut between two folders and never after the letter of the drive.</summary>
    private static string Show(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).Replace("\\", "\\\u200b").Replace(":", ":\u2060");
}
