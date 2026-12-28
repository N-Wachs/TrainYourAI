using Godot;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game.Updates;

/// <summary>
/// What happens once after the start of the game: first the features since the last visit, then the question
/// whether a newer version should be installed.
/// </summary>
public partial class UpdateFlow : Node
{
    private const int DiskFull = unchecked((int)0x80070070);

    /// <summary>A new game builds the whole garage again, but that is not a new start.</summary>
    private static bool _hasRun;

    private readonly UpdateLog _log;
    private readonly VisitStore _visits;
    private readonly UpdateWindow _window;
    private readonly Func<bool> _mayInterrupt;
    private readonly UpdateFolder _folder = new(Path.GetDirectoryName(OS.GetExecutablePath())!);
    private readonly UpdateDownload _download;

    /// <param name="mayInterrupt">False while the player is busy, then a window has to wait.</param>
    public UpdateFlow(UpdateLog log, VisitStore visits, UpdateWindow window, Func<bool> mayInterrupt)
    {
        _log = log;
        _visits = visits;
        _window = window;
        _mayInterrupt = mayInterrupt;
        _download = new UpdateDownload(_folder);
    }

    public UpdateFlow() : this(null!, null!, null!, () => false)
    {
    }

    /// <summary>The installer is waiting for the end of the game.</summary>
    public event Action? QuitRequested;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (_hasRun)
        {
            return;
        }

        _hasRun = true;
        try
        {
            await Run();
        }
        catch (ObjectDisposedException)
        {
            // The game was closed or started anew in the meantime.
        }
        catch (Exception exception)
        {
            GD.PushError($"The search for updates failed: {exception.Message}");
        }
    }

    public override void _Process(double delta) => _window.ShowProgress(_download.LoadedBytes);

    private async Task Run()
    {
        await ShowNews();
        if (!CanUpdate())
        {
            return;
        }

        await Task.Run(_folder.Delete);
        ReleaseInfo? release = await Task.Run(() => UpdateDownload.FindNewer(_log.Current));
        if (release == null)
        {
            return;
        }

        while (IsInstanceValid(this) && !_mayInterrupt())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        if (!IsInstanceValid(this))
        {
            return;
        }

        bool isWanted = OS.GetCmdlineUserArgs().Contains(UpdateInstaller.FailedArgument)
            ? await _window.ShowProblem("The update cannot be installed", $"Files of the game could not be replaced. {GetUnchangedText()}", "Try again")
            : await _window.ShowAvailable(release, _log.Current);
        while (isWanted)
        {
            isWanted = await Update(release);
        }

        _window.Close();
    }

    /// <summary>Only the exported game can replace itself, not the one in the editor.</summary>
    private static bool CanUpdate() => OS.HasFeature("template") && OS.HasFeature("windows");

    private async Task ShowNews()
    {
        IReadOnlyList<UpdateEntry> entries = _visits.LastVisit is { } visit ? _log.GetNewSince(visit.Version) : [];
        if (entries.Count > 0)
        {
            await _window.ShowNews(entries, _visits.LastVisit!.Date);
            _window.Close();
        }

        _visits.Save(_log.Current);
    }

    /// <returns>True if the player wants to try it again.</returns>
    private async Task<bool> Update(ReleaseInfo release)
    {
        if (!await Task.Run(_folder.Prepare))
        {
            string text = "Windows does not allow changes in the folder of the game. Move the game to another folder, "
                + $"for example Documents, or download version {release.Version} yourself.";
            if (await _window.ShowProblem("The update cannot be installed", text, "Open download page"))
            {
                OS.ShellOpen(release.Page.AbsoluteUri);
            }

            return false;
        }

        using var cancel = new CancellationTokenSource();
        _window.ShowLoading(release, cancel.Cancel);
        try
        {
            await Task.Run(() => _download.Load(release, cancel.Token));
            _window.ShowInstalling(release);
            await Task.Run(_download.StartInstaller);
            QuitRequested?.Invoke();
            return false;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            await Task.Run(_folder.Delete);
            return false;
        }
        catch (Exception exception) when (exception is not ObjectDisposedException)
        {
            GD.PushWarning($"The update failed: {exception.Message}");
            await Task.Run(_folder.Delete);
            return await ShowFailed(exception);
        }
    }

    private Task<bool> ShowFailed(Exception exception) => exception switch
    {
        HttpRequestException or OperationCanceledException or HttpIOException =>
            _window.ShowProblem("The download stopped", $"Check your internet connection. {GetUnchangedText()}", "Try again"),
        IOException { HResult: DiskFull } =>
            _window.ShowProblem("Not enough storage", $"The update needs more free space on the drive of the game. {GetUnchangedText()}", "Try again"),
        IOException when _download.LoadedBytes > 0 && exception.InnerException is System.Net.Sockets.SocketException =>
            _window.ShowProblem("The download stopped", $"Check your internet connection. {GetUnchangedText()}", "Try again"),
        _ => _window.ShowProblem("The update did not work", GetUnchangedText(), "Try again"),
    };

    private string GetUnchangedText() => $"Nothing was changed, you still have version {_log.Current}.";
}
