using System.Text.Json.Nodes;

namespace TrainYourAI.Simulation.Online;

/// <summary>Finds out for the host what has changed since the last time. All guests get the same updates.</summary>
public sealed class StateSender
{
    private readonly Game _game;
    private readonly Dictionary<string, Known> _known = [];
    private int _number;

    public StateSender(Game game)
    {
        _game = game;
        _game.StartSharing();
        CreateUpdate();
    }

    /// <summary>Everything up to the last update, for a new guest. The next update fits to it.</summary>
    public StateUpdate CreateFull() => new()
    {
        Number = _number,
        IsFull = true,
        Changes = _known.ToDictionary(thing => thing.Key, thing => Parse(thing.Value.Bytes)),
    };

    /// <param name="withChecksum">Lets the guests check whether they still have the same state.</param>
    public StateUpdate CreateUpdate(bool withChecksum = false)
    {
        var update = new StateUpdate { Number = ++_number, Events = _game.TakeSharedEvents() };
        var gone = new HashSet<string>(_known.Keys);
        foreach ((string key, object thing) in _game.GetSharedThings())
        {
            gone.Remove(key);
            Known? known = _known.GetValueOrDefault(key);
            object? stamp = SharedState.GetStamp(thing);
            if (known != null && stamp != null && stamp.Equals(known.Stamp))
            {
                continue;
            }

            byte[] bytes = SharedState.Write(thing);
            byte[]? before = known?.Bytes;
            if (before != null && bytes.AsSpan().SequenceEqual(before))
            {
                _known[key] = known! with { Stamp = stamp };
                continue;
            }

            _known[key] = new Known(bytes, stamp);
            if ((before == null ? Parse(bytes) : JsonPatch.Create(Parse(before), Parse(bytes))) is { } patch)
            {
                update.Changes[key] = patch;
            }
        }

        foreach (string key in gone)
        {
            _known.Remove(key);
            update.Removed.Add(key);
        }

        if (withChecksum)
        {
            update.Checksum = SharedState.GetChecksum(_known.Select(thing => (thing.Key, thing.Value.Bytes)));
        }

        return update;
    }

    /// <param name="Stamp">If it is still the same, the thing has not changed and does not have to be written again.</param>
    private sealed record Known(byte[] Bytes, object? Stamp);

    private static JsonObject Parse(byte[] bytes) => JsonNode.Parse(bytes)!.AsObject();
}
