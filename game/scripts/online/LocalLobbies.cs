using System.Text.Json;
using EOSG;
using TrainYourAI.Simulation.Online;
using GDictionary = Godot.Collections.Dictionary;

namespace TrainYourAI.Game.Online;

/// <summary>
/// Only for the online test: several games on one PC without Epic, because there one PC always counts as the same player.
/// The list is a file in a shared folder. Players cannot switch this on.
/// </summary>
public sealed class LocalLobbies(string folder) : Lobbies
{
    private const int Port = 47_815;

    private readonly string _path = Path.Combine(folder, "lobby.json");
    private LobbyEntry? _own;

    public override bool IsAvailable => true;

    public override Task<bool> Connect() => Task.FromResult(true);

    public override Task<IReadOnlyList<LobbyEntry>?> Search()
    {
        // A test with a bad connection puts itself in between and writes its own port into this file.
        string detour = Path.Combine(folder, "detour.txt");
        List<LobbyEntry> found = File.Exists(_path) ? [JsonSerializer.Deserialize<LobbyEntry>(File.ReadAllText(_path))!] : [];
        return Task.FromResult<IReadOnlyList<LobbyEntry>?>(File.Exists(detour) ? found.ConvertAll(entry => entry with { Id = $"127.0.0.1:{File.ReadAllText(detour).Trim()}" }) : found);
    }

    public override async Task<bool> Open(LobbyEntry entry)
    {
        HMultiplayer.Transport = HMultiplayer.TransportEnum.Enet;
        if (!await HMultiplayer.HostAsync(new GDictionary { ["max_players"] = OnlineRules.MostPlayers, ["port"] = Port }))
        {
            return false;
        }

        _own = entry with { Id = $"127.0.0.1:{Port}" };
        Write(_own);
        return true;
    }

    public override async Task<JoinResult> Join(LobbyEntry entry)
    {
        HMultiplayer.Transport = HMultiplayer.TransportEnum.Enet;
        return await HMultiplayer.JoinAsync(entry.Id) ? JoinResult.Connected
            : HMultiplayer.LastResult == Result.Canceled ? JoinResult.Canceled : JoinResult.Unreachable;
    }

    public override Task ShowGarage(string garage)
    {
        if (_own != null)
        {
            Write(_own = _own with { Garage = garage });
        }

        return Task.CompletedTask;
    }

    public override string GetUserId(long peer) => $"peer {peer}";

    public override Task Remove(string userId) => Task.CompletedTask;

    public override Task Leave()
    {
        if (_own != null)
        {
            _own = null;
            File.Delete(_path);
        }

        return base.Leave();
    }

    private void Write(LobbyEntry entry) => File.WriteAllText(_path, JsonSerializer.Serialize(entry));
}
