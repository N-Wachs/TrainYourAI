using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainYourAI.Simulation.Online;

/// <summary>What has changed in the game of the host since the update before.</summary>
public sealed class StateUpdate
{
    /// <summary>Goes up by one every time. A gap means that something is missing, then the guest needs everything again.</summary>
    public int Number { get; set; }

    /// <summary>True if this is the whole state, for somebody who has just joined.</summary>
    public bool IsFull { get; set; }

    public List<string> Removed { get; set; } = [];

    /// <summary>The changed values of every changed thing, see <see cref="JsonPatch"/>.</summary>
    public Dictionary<string, JsonObject> Changes { get; set; } = [];

    public List<GameEvent> Events { get; set; } = [];

    /// <summary>Only sometimes: the checksum of the whole state after this update.</summary>
    public ulong? Checksum { get; set; }

    public byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this);

    /// <summary>Null if this is no update.</summary>
    public static StateUpdate? Read(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<StateUpdate>(bytes);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}

/// <summary>
/// The differences between two JSON objects as another JSON object (RFC 7396): only the changed values, null for a removed one.
/// So the objects themselves must not contain null, only their lists can.
/// </summary>
internal static class JsonPatch
{
    /// <summary>Null if nothing is different.</summary>
    public static JsonObject? Create(JsonObject before, JsonObject after)
    {
        var patch = new JsonObject();
        foreach ((string name, JsonNode? value) in after)
        {
            if (!before.TryGetPropertyValue(name, out JsonNode? old))
            {
                patch[name] = value?.DeepClone();
            }
            else if (old is JsonObject oldObject && value is JsonObject newObject)
            {
                if (Create(oldObject, newObject) is { } inner)
                {
                    patch[name] = inner;
                }
            }
            else if (!JsonNode.DeepEquals(old, value))
            {
                patch[name] = value?.DeepClone();
            }
        }

        foreach ((string name, _) in before)
        {
            if (!after.ContainsKey(name))
            {
                patch[name] = null;
            }
        }

        return patch.Count == 0 ? null : patch;
    }

    public static void Apply(JsonObject target, JsonObject patch)
    {
        foreach ((string name, JsonNode? value) in patch)
        {
            if (value == null)
            {
                target.Remove(name);
            }
            else if (value is JsonObject inner && target[name] is JsonObject existing)
            {
                Apply(existing, inner);
            }
            else
            {
                target[name] = value.DeepClone();
            }
        }
    }
}
