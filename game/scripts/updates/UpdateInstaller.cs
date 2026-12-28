using System.Diagnostics;
using Godot;

namespace TrainYourAI.Game.Updates;

/// <summary>
/// Runs inside the new version, which was unpacked into the folder of the update and started without a window.
/// Puts the new files in the place of the old ones and starts the game. If something fails, the old files come back.
/// </summary>
public static class UpdateInstaller
{
    public const string Argument = "install-update";

    /// <summary>The game is started with this if the old version had to stay.</summary>
    public const string FailedArgument = "update-failed";

    private const int LongestWaitMilliseconds = 60_000;

    public static void Run(string[] arguments)
    {
        int index = Array.IndexOf(arguments, Argument);
        if (arguments.Length < index + 3 || !int.TryParse(arguments[index + 1], out int gameProcess))
        {
            GD.PushError("The installer needs the process and the folder of the game");
            return;
        }

        var folder = new UpdateFolder(arguments[index + 2]);
        string newVersion = Path.GetDirectoryName(Path.GetFullPath(OS.GetExecutablePath()))!;
        if (!newVersion.StartsWith(folder.Unpacked, StringComparison.OrdinalIgnoreCase))
        {
            GD.PushError("The installer only works from the folder of the update");
            return;
        }

        if (!WaitForEnd(gameProcess))
        {
            GD.PushError("The game is still running, nothing was installed");
            return;
        }

        bool isInstalled = Install(folder, newVersion);
        var start = new ProcessStartInfo(Path.Combine(folder.Game, UpdateFolder.ExeName)) { UseShellExecute = false, WorkingDirectory = folder.Game };
        if (!isInstalled)
        {
            start.ArgumentList.Add("--");
            start.ArgumentList.Add(FailedArgument);
        }

        using Process? game = Process.Start(start);
    }

    private static bool WaitForEnd(int processId)
    {
        try
        {
            using Process game = Process.GetProcessById(processId);
            return game.WaitForExit(LongestWaitMilliseconds);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            // It is already closed.
            return true;
        }
    }

    private static bool Install(UpdateFolder folder, string newVersion)
    {
        // What has to be moved back if something fails, the last step first.
        var steps = new Stack<(string From, string To)>();
        try
        {
            CopyFolder(newVersion, folder.Ready);
            Directory.CreateDirectory(folder.Old);
            foreach (string newPath in Directory.GetFileSystemEntries(folder.Ready))
            {
                string name = Path.GetFileName(newPath);
                string place = Path.Combine(folder.Game, name);
                if (Path.Exists(place))
                {
                    Move(place, Path.Combine(folder.Old, name), steps);
                }

                Move(newPath, place, steps);
            }

            return true;
        }
        catch (Exception exception) when (UpdateFolder.IsFileProblem(exception))
        {
            GD.PushError($"The update cannot be installed: {exception.Message}");
            while (steps.TryPop(out (string From, string To) step))
            {
                MoveBack(step.From, step.To);
            }

            return false;
        }
    }

    private static void Move(string from, string to, Stack<(string From, string To)> steps)
    {
        MoveEntry(from, to);
        steps.Push((from, to));
    }

    /// <summary>Goes on after a problem, so that as many old files as possible are back.</summary>
    private static void MoveBack(string from, string to)
    {
        try
        {
            MoveEntry(to, from);
        }
        catch (Exception exception) when (UpdateFolder.IsFileProblem(exception))
        {
            GD.PushError($"{to} cannot be moved back: {exception.Message}");
        }
    }

    private static void MoveEntry(string from, string to) => UpdateFolder.Retry(() =>
    {
        if (Directory.Exists(from))
        {
            Directory.Move(from, to);
        }
        else
        {
            File.Move(from, to);
        }
    });

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        }

        foreach (string inner in Directory.GetDirectories(from))
        {
            CopyFolder(inner, Path.Combine(to, Path.GetFileName(inner)));
        }
    }
}
