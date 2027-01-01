using System.Text.Json;
using EOSG;
using Godot;
using TrainYourAI.Simulation.Online;
using GDictionary = Godot.Collections.Dictionary;

namespace TrainYourAI.Game.Online;

/// <summary>
/// Lobbies of Epic Online Services. Nothing is sent to Epic before Connect is called, and that only happens after
/// the player has agreed. All connections run through the relay of Epic, so players do not see each other's IP address.
/// </summary>
public sealed class EpicLobbies(string version) : Lobbies
{
    /// <summary>The release workflow writes this file next to the game. It never belongs into the repository.</summary>
    private const string FileName = "epic_credentials.json";
    private const string PathVariable = "TRAINYOURAI_EPIC_CREDENTIALS";
    private const string PrivateFolder = "TrainYourAI_private";
    private const string Bucket = "trainyourai";

    private const string NameKey = "name";
    private const string HostKey = "host";
    private const string GarageKey = "garage";
    private const string LockedKey = "locked";
    private const string VersionKey = "version";

    /// <summary>The most that Epic gives in one search.</summary>
    private const int MostResults = 200;

    private readonly Dictionary<string, HLobby> _found = [];
    private IReadOnlyList<LobbyEntry>? _lastResult;
    private HCredentials? _credentials;
    private bool _wasSearched;
    private Task<bool>? _connecting;

    public override bool IsAvailable => GetCredentials() != null;

    public override Task<bool> Connect()
    {
        // Two attempts at the same time would disturb each other.
        if (_connecting is not { IsCompleted: false })
        {
            _connecting = ConnectOnce();
        }

        return _connecting;
    }

    public override async Task<IReadOnlyList<LobbyEntry>?> Search()
    {
        HLobbies.MaxSearchResults = MostResults;
        IReadOnlyList<HLobby> lobbies = await HLobbies.SearchByBucketIdAsync(Bucket);
        if (HLobbies.LastResult == Result.TooManyRequests)
        {
            // Epic allows about 30 searches per minute. Until then the last list is better than an error.
            return _lastResult;
        }

        if (HLobbies.LastResult is not (Result.Success or Result.NotFound))
        {
            return null;
        }

        _found.Clear();
        var entries = new List<LobbyEntry>();
        foreach (HLobby lobby in lobbies)
        {
            // Everybody could write anything into a lobby.
            string name = Read(lobby, NameKey, OnlineRules.LongestLobbyName);
            string host = Read(lobby, HostKey, OnlineRules.LongestName);
            if (name.Length == 0 || host.Length == 0)
            {
                continue;
            }

            _found[lobby.LobbyId] = lobby;
            entries.Add(new LobbyEntry(lobby.LobbyId, name, host, (int)(lobby.MaxMembers - lobby.OpenSlots), Read(lobby, GarageKey, 24),
                Read(lobby, LockedKey, 5) == "yes", Read(lobby, VersionKey, 12)));
        }

        return _lastResult = entries;
    }

    public override async Task<bool> Open(LobbyEntry entry)
    {
        HMultiplayer.Transport = HMultiplayer.TransportEnum.Eos;
        return await HMultiplayer.HostAsync(new GDictionary
        {
            ["max_players"] = OnlineRules.MostPlayers,
            ["bucket_id"] = Bucket,
            ["attributes"] = new GDictionary
            {
                [NameKey] = entry.Name,
                [HostKey] = entry.Host,
                [GarageKey] = entry.Garage,
                [LockedKey] = entry.IsLocked ? "yes" : "no",
                [VersionKey] = entry.Version,
            },
        });
    }

    public override async Task<JoinResult> Join(LobbyEntry entry)
    {
        HMultiplayer.Transport = HMultiplayer.TransportEnum.Eos;
        Variant target = _found.TryGetValue(entry.Id, out HLobby? lobby) ? lobby.Native : entry.Id;
        if (await HMultiplayer.JoinAsync(target))
        {
            return JoinResult.Connected;
        }

        return HMultiplayer.LastResult switch
        {
            Result.Canceled => JoinResult.Canceled,
            Result.LobbyTooManyPlayers => JoinResult.Full,
            _ => JoinResult.Unreachable,
        };
    }

    public override async Task ShowGarage(string garage)
    {
        if (HMultiplayer.Lobby is { } lobby && lobby.SetAttribute(GarageKey, garage))
        {
            await lobby.UpdateAsync();
        }
    }

    public override string GetUserId(long peer) => HMultiplayer.GetPeerUserId(peer);

    public override async Task Remove(string userId)
    {
        if (HMultiplayer.Lobby?.GetMemberByProductUserId(userId) is { } member)
        {
            await member.KickAsync();
        }
    }

    private async Task<bool> ConnectOnce()
    {
        if (GetCredentials() is not { } credentials)
        {
            return false;
        }

        if (!HPlatform.IsReady() && !await HPlatform.SetupEosAsync(credentials))
        {
            return false;
        }

        HP2P.SetRelayControl(P2P.RelayControl.ForceRelays);

        // Epic only gets this word as the name, the real one is only for the other players in the lobby.
        return HAuth.IsLoggedIn() || await HAuth.LoginAnonymousAsync("Player");
    }

    private static string Read(HLobby lobby, string key, int longest) => OnlineRules.Clean(lobby.GetAttributeValue(key, "").AsString(), longest);

    private HCredentials? GetCredentials()
    {
        if (_wasSearched)
        {
            return _credentials;
        }

        _wasSearched = true;
        string? path = FindFile();
        try
        {
            if (path != null && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) is { } values)
            {
                _credentials = new HCredentials
                {
                    ProductName = "TrainYourAI",
                    ProductVersion = version,
                    ProductId = values["product_id"],
                    SandboxId = values["sandbox_id"],
                    DeploymentId = values["deployment_id"],
                    ClientId = values["client_id"],
                    ClientSecret = values["client_secret"],
                };
            }
        }
        catch (Exception exception) when (exception is IOException or JsonException or KeyNotFoundException or UnauthorizedAccessException)
        {
            // Without the text of the error, it could contain a part of the file.
            GD.PushWarning($"The access data of Epic cannot be read: {exception.GetType().Name}");
        }

        return _credentials;
    }

    /// <summary>Beside the exported game. While developing it is in a private folder beside the repository.</summary>
    private static string? FindFile()
    {
        if (System.Environment.GetEnvironmentVariable(PathVariable) is { Length: > 0 } given)
        {
            return File.Exists(given) ? given : null;
        }

        if (OS.HasFeature("template"))
        {
            string beside = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, FileName);
            return File.Exists(beside) ? beside : null;
        }

        for (var folder = new DirectoryInfo(ProjectSettings.GlobalizePath("res://")); folder != null; folder = folder.Parent)
        {
            string path = Path.Combine(folder.FullName, PrivateFolder, FileName);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }
}
