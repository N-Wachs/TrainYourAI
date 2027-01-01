using TrainYourAI.Simulation.Saves;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Moving all saves into a folder that the player has chosen.</summary>
public sealed class SaveFoldersTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("TrainYourAI").FullName;
    private readonly string _from;
    private readonly string _to;

    public SaveFoldersTests()
    {
        _from = Path.Combine(_root, "from");
        _to = Directory.CreateDirectory(Path.Combine(_root, "to")).FullName;
        Write("from/savegame.json", "solo");
        Write("from/savegame_backup.json", "before");
        Write("from/settings.json", "settings");
        Write("from/online/1/savegame.json", "online");
        Write("from/online/1/backup/savegame.json", "online before");
        Write("from/logs/game.log", "log");
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void AllSavesMoveAndNothingElse()
    {
        Assert.Equal(SaveFolderProblem.None, SaveFolders.Check(_from, _to, GameFolder));
        Assert.False(SaveFolders.HasSaves(_to));
        SaveFolders.Copy(_from, _to);
        Assert.Equal("solo", Read("from/savegame.json"));
        SaveFolders.Delete(_from);

        Assert.Equal(["online/1/backup/savegame.json", "online/1/savegame.json", "savegame.json", "savegame_backup.json"], List(_to));
        Assert.Equal("online before", Read("to/online/1/backup/savegame.json"));
        Assert.Equal(["logs/game.log", "settings.json"], List(_from));
        Assert.False(Directory.Exists(Path.Combine(_from, "online")));
        Assert.True(SaveFolders.HasSaves(_to));
        Assert.False(SaveFolders.HasSaves(_from));
    }

    [Fact]
    public void AfterAProblemEverythingIsAsBefore()
    {
        Write("to/online/1/backup/savegame.json", "of somebody else");
        string[] before = List(_from);
        Assert.Throws<IOException>(() => SaveFolders.Copy(_from, _to));
        Assert.Equal(before, List(_from));
        Assert.Equal(["online/1/backup/savegame.json"], List(_to));
        Assert.Equal("of somebody else", Read("to/online/1/backup/savegame.json"));
    }

    [Fact]
    public void OnlineSavesAloneAreAlsoSaves()
    {
        Assert.False(SaveFolders.HasSaves(Path.Combine(_root, "missing")));
        Write("to/online/2/info.json", "");
        Assert.False(SaveFolders.HasSaves(_to));
        Write("to/online/2/savegame_backup.json", "");
        Assert.True(SaveFolders.HasSaves(_to));
    }

    [Fact]
    public void WrongFoldersAreRefused()
    {
        Assert.Equal(SaveFolderProblem.Same, SaveFolders.Check(_from, _from + Path.DirectorySeparatorChar, GameFolder));
        Assert.Equal(SaveFolderProblem.Reserved, SaveFolders.Check(_from, Path.Combine(_from, "online", "1"), GameFolder));
        foreach (string replaced in new[] { ".update", "licenses", "data_TrainYourAI_windows_x86_64" })
        {
            Assert.Equal(SaveFolderProblem.Reserved, SaveFolders.Check(_from, Path.Combine(GameFolder, replaced, "saves"), GameFolder));
        }

        Assert.Equal(SaveFolderProblem.NotWritable, SaveFolders.Check(_from, Path.Combine(_root, "missing"), GameFolder));
        Assert.Equal(SaveFolderProblem.None, SaveFolders.Check(_from, Directory.CreateDirectory(Path.Combine(GameFolder, "saves")).FullName, GameFolder));
        Assert.Equal(SaveFolderProblem.None, SaveFolders.Check(_from, _root, GameFolder));
        Assert.Empty(List(_to));
    }

    [Theory]
    [InlineData("")]
    [InlineData("saves")]
    [InlineData("?:\\<>|")]
    public void WrongPathsCannotBeRead(string folder) => Assert.False(SaveFolders.CanRead(folder));

    private string GameFolder => Path.Combine(_root, "game");

    private void Write(string file, string text)
    {
        string path = Path.Combine(_root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private string Read(string file) => File.ReadAllText(Path.Combine(_root, file));

    private static string[] List(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/')).Order(StringComparer.Ordinal)];
}
