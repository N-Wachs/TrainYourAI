using Godot;
using TrainYourAI.Game.Online;

namespace TrainYourAI.Game;

/// <summary>How the game was started: by a player, or for one of the two tests. They have their own folders and never touch the real save game.</summary>
/// <param name="IsSelfTest">Always starts a new game with the standard settings.</param>
/// <param name="OnlineTestFolder">The folder that the games of an online test share, null if this is none.</param>
public sealed record StartOptions(bool IsSelfTest, string? OnlineTestFolder)
{
    /// <summary>Real keys, the real mouse and the window of the player stay out of it.</summary>
    public bool IsTest => IsSelfTest || OnlineTestFolder != null;

    /// <summary>For the settings, and for the saves if the player has not chosen another folder.</summary>
    public string UserFolder => OnlineTestFolder != null ? OnlineTest.UserFolder : IsSelfTest ? "user://selftest/" : "user://";

    public static StartOptions Read()
    {
        string? onlineTest = OnlineTest.GetFolder();
        return new StartOptions(onlineTest == null && OS.GetCmdlineUserArgs().Contains("selftest"), onlineTest);
    }

    /// <summary>The online test needs no access to Epic, except for the one that checks exactly this.</summary>
    public Lobbies CreateLobbies(string version) =>
        OnlineTestFolder != null && !OnlineTest.UsesEpic ? new LocalLobbies(OnlineTestFolder) : new EpicLobbies(version);
}
