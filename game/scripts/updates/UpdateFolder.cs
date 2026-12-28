namespace TrainYourAI.Game.Updates;

/// <summary>
/// The places of an update. All of them are inside the folder of the game, so the files only have to be moved
/// at the end and never copied to another drive.
/// </summary>
public sealed class UpdateFolder(string gameFolder)
{
    public const string ExeName = "TrainYourAI.exe";

    private const int Attempts = 20;
    private const int PauseMilliseconds = 500;

    public string Game { get; } = Path.GetFullPath(gameFolder);

    public string Root => Path.Combine(Game, ".update");

    public string Zip => Path.Combine(Root, "download.zip");

    /// <summary>The unpacked new version. It runs from here while it installs itself.</summary>
    public string Unpacked => Path.Combine(Root, "new");

    /// <summary>A copy of the new version that is moved into the folder of the game.</summary>
    public string Ready => Path.Combine(Root, "ready");

    /// <summary>The files of the old version until the new one is complete.</summary>
    public string Old => Path.Combine(Root, "old");

    /// <summary>Empties the folder of the update. False if Windows does not allow changes here.</summary>
    public bool Prepare()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, true);
            }

            Directory.CreateDirectory(Root);
            return true;
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            return false;
        }
    }

    /// <summary>After an update the installer may still be running for a moment.</summary>
    public void Delete()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Retry(() => Directory.Delete(Root, true));
            }
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            // The next start tries it again.
        }
    }

    public static bool IsFileProblem(Exception exception) => exception is IOException or UnauthorizedAccessException;

    /// <summary>Virus scanners like to hold new files for a moment.</summary>
    public static void Retry(Action action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception exception) when (IsFileProblem(exception) && attempt < Attempts)
            {
                Thread.Sleep(PauseMilliseconds);
            }
        }
    }
}
