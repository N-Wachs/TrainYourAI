namespace TrainYourAI.Simulation.Saves;

public enum SaveFolderProblem
{
    None,

    /// <summary>The saves are already there.</summary>
    Same,

    /// <summary>Inside the online saves, or where an update replaces everything.</summary>
    Reserved,
    NotWritable,
}

/// <summary>The folder with the solo game and all online saves, and how they get into another one without being lost.</summary>
public static class SaveFolders
{
    private const string SoloFiles = "savegame*";
    private const string OnlineFolder = "online";

    /// <summary>False for example if the drive is not connected.</summary>
    public static bool CanRead(string folder)
    {
        try
        {
            return Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Take(1).Count() >= 0;
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            return false;
        }
    }

    public static bool HasSaves(string folder) => CanRead(folder)
        && (Directory.EnumerateFiles(folder, "savegame*.json").Any() || (Directory.Exists(Path.Combine(folder, OnlineFolder))
            && Directory.EnumerateDirectories(Path.Combine(folder, OnlineFolder)).Any(save => Directory.EnumerateFiles(save, "savegame*.json").Any())));

    public static bool AreSame(string folder, string other) => string.Equals(Clean(folder), Clean(other), StringComparison.OrdinalIgnoreCase);

    /// <param name="gameFolder">The folder of the exe. An update replaces some of its folders completely.</param>
    public static SaveFolderProblem Check(string current, string wanted, string gameFolder)
    {
        if (AreSame(current, wanted))
        {
            return SaveFolderProblem.Same;
        }

        string inGame = Path.GetRelativePath(Clean(gameFolder), Clean(wanted)).Split(Path.DirectorySeparatorChar)[0];
        if (IsInside(Path.Combine(current, OnlineFolder), wanted) || inGame is ".update" or "licenses" || inGame.StartsWith("data_", StringComparison.OrdinalIgnoreCase))
        {
            return SaveFolderProblem.Reserved;
        }

        return CanWrite(wanted) ? SaveFolderProblem.None : SaveFolderProblem.NotWritable;
    }

    /// <summary>Copies all saves and compares every copy. After a problem nothing of it is left, the originals are never touched.</summary>
    /// <exception cref="IOException">Nothing was copied.</exception>
    /// <exception cref="UnauthorizedAccessException">Nothing was copied.</exception>
    public static void Copy(string from, string to)
    {
        List<string> copies = [];
        List<string> folders = [];
        try
        {
            foreach (string file in FindFiles(from))
            {
                string copy = Path.Combine(to, Path.GetRelativePath(from, file));
                CreateFolder(Path.GetDirectoryName(copy)!, folders);
                if (File.Exists(copy))
                {
                    throw new IOException($"{copy} already exists");
                }

                copies.Add(copy);
                File.Copy(file, copy);
                if (!File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(copy)))
                {
                    throw new IOException($"{copy} is not the same as the original");
                }
            }
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            DeleteFiles(copies);
            DeleteEmpty(folders);
            throw;
        }
    }

    /// <summary>Only the saves, everything else in the folder belongs to somebody else. What cannot be deleted stays.</summary>
    public static void Delete(string folder)
    {
        string[] files = [.. FindFiles(folder)];
        DeleteFiles(files);
        string online = Path.Combine(folder, OnlineFolder);
        if (Directory.Exists(online))
        {
            DeleteEmpty([online, .. Directory.EnumerateDirectories(online, "*", SearchOption.AllDirectories).OrderBy(path => path.Length)]);
        }
    }

    public static bool IsFileProblem(Exception exception) => exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
        or System.Security.SecurityException;

    private static IEnumerable<string> FindFiles(string folder)
    {
        string online = Path.Combine(folder, OnlineFolder);
        return
        [
            .. Directory.EnumerateFiles(folder, SoloFiles),
            .. Directory.Exists(online) ? Directory.EnumerateFiles(online, "*", SearchOption.AllDirectories) : [],
        ];
    }

    private static void CreateFolder(string folder, List<string> created)
    {
        if (!Directory.Exists(folder))
        {
            if (Path.GetDirectoryName(folder) is { } parent)
            {
                CreateFolder(parent, created);
            }

            Directory.CreateDirectory(folder);
            created.Add(folder);
        }
    }

    private static void DeleteFiles(IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            Try(() => File.Delete(file));
        }
    }

    /// <param name="folders">The outer ones first.</param>
    private static void DeleteEmpty(IEnumerable<string> folders)
    {
        foreach (string folder in folders.Reverse())
        {
            // Without the second value it only works for empty folders.
            Try(() => Directory.Delete(folder));
        }
    }

    private static bool CanWrite(string folder)
    {
        try
        {
            string file = Path.Combine(folder, $"test_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(file, "TrainYourAI");
            File.Delete(file);
            return true;
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            return false;
        }
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            // It only stays there without being used.
        }
    }

    private static bool IsInside(string outer, string inner) =>
        (Clean(inner) + Path.DirectorySeparatorChar).StartsWith(Clean(outer) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static string Clean(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
