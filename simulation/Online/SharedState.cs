using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Online;

/// <summary>What the players see of the open prompt or task. Not part of a save game, but everybody has to see the same.</summary>
internal sealed class TurnState
{
    public int Run { get; set; }

    public int Turn { get; set; }

    public RatingTask? Task { get; set; }

    public List<RatingTask> Suggestions { get; set; } = [];
}

/// <summary>The state as a list of things with a name, so only what has changed has to be sent.</summary>
internal static class SharedState
{
    public const string Root = "state";
    public const string Pcs = "pc";
    public const string Orders = "order";
    public const string Tokenizers = "tokenizer";
    public const string Models = "model";
    public const string Contracts = "contract";
    public const string Releases = "release";
    public const string Run = "run";
    public const string FinishedModel = "finished";
    public const string Turn = "turn";
    public const string Pages = "page";

    private static readonly string[] OwnThings =
    [
        nameof(GameState.Pcs), nameof(GameState.Orders), nameof(GameState.Tokenizers), nameof(GameState.Models), nameof(GameState.Contracts),
        nameof(GameState.Releases), nameof(GameState.Run), nameof(GameState.FinishedModel),
    ];

    /// <summary>These objects stay the same when their values change, because the interface keeps them.</summary>
    private static readonly Type[] LastingTypes = [typeof(MachineJob), typeof(Trend), typeof(RatingTask)];

    public static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        IgnoreReadOnlyProperties = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { RemoveOwnThings } },
    };

    public static string GetKey(string kind, object id) => FormattableString.Invariant($"{kind}/{id}");

    public static IEnumerable<(string Key, object Value)> GetThings(GameState state, IEnumerable<TokenPage> pages)
    {
        yield return (Root, state);
        for (int index = 0; index < state.Pcs.Count; index++)
        {
            yield return (GetKey(Pcs, index), state.Pcs[index]);
        }

        foreach (Order order in state.Orders)
        {
            yield return (GetKey(Orders, order.Id), order);
        }

        foreach (Tokenizer tokenizer in state.Tokenizers)
        {
            yield return (GetKey(Tokenizers, tokenizer.Id), tokenizer);
        }

        foreach (AiModel model in state.Models)
        {
            yield return (GetKey(Models, model.Id), model);
        }

        foreach (HostingContract contract in state.Contracts)
        {
            yield return (GetKey(Contracts, contract.Id), contract);
        }

        foreach ((string kind, Release release) in state.Releases)
        {
            yield return (GetKey(Releases, kind), release);
        }

        if (state.FinishedModel is { } finished)
        {
            yield return (GetKey(FinishedModel, finished.Id), finished);
        }

        if (state.Run is { } run)
        {
            yield return (GetKey(Run, run.Id), run);
            yield return (GetKey(Turn, run.Id), new TurnState { Run = run.Id, Turn = run.Turn, Task = run.Task, Suggestions = run.Suggestions });
        }

        foreach (TokenPage page in pages)
        {
            yield return (GetKey(Pages, page.Tokenizer.Id), page.GetData());
        }
    }

    public static byte[] Write(object thing) => JsonSerializer.SerializeToUtf8Bytes(thing, thing.GetType(), Options);

    /// <summary>
    /// Models and tokenizers are by far the biggest things and hardly ever change. This notices a change much faster than writing
    /// them. Null for everything else.
    /// </summary>
    public static object? GetStamp(object thing) => thing switch
    {
        // A finished model never changes, except for these two.
        AiModel model => (model, model.WasReleased, string.Join(',', model.LayerBits)),
        Tokenizer tokenizer => (tokenizer, TokenIndex.Get(tokenizer.Tokens), tokenizer.Name, string.Join('|', tokenizer.DatasetIds)),
        _ => null,
    };

    /// <summary>Takes over the changed values.</summary>
    /// <param name="full">All values of the thing after the change.</param>
    public static void Apply(object target, JsonObject patch, JsonObject full)
    {
        foreach ((string name, JsonNode? change) in patch)
        {
            if (target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance) is not { CanWrite: true } property)
            {
                continue;
            }

            JsonNode? value = full[name];
            if (change is JsonObject inner && value is JsonObject innerFull && LastingTypes.Contains(property.PropertyType)
                && property.GetValue(target) is { } existing)
            {
                Apply(existing, inner, innerFull);
            }
            else if (value != null)
            {
                property.SetValue(target, value.Deserialize(property.PropertyType, Options));
            }
        }

        // A missing value is null, and values that cannot be null are never missing. The patch does not name all of them: a full state
        // only contains what is there, but the copy can still have something from before.
        foreach (JsonPropertyInfo property in Options.GetTypeInfo(target.GetType()).Properties)
        {
            if (!full.ContainsKey(property.Name) && property is { Get: { } get, Set: { } set } && get(target) != null)
            {
                set(target, null);
            }
        }
    }

    /// <summary>
    /// The same number for the same content, no matter in which order the entries of a dictionary are.
    /// </summary>
    public static ulong GetChecksum(IEnumerable<(string Key, byte[] Bytes)> things)
    {
        ulong sum = 0;
        foreach ((string key, byte[] bytes) in things)
        {
            var reader = new Utf8JsonReader(bytes);
            reader.Read();
            sum += Mix(Hash(Encoding.UTF8.GetBytes(key)), HashValue(ref reader));
        }

        return sum;
    }

    private static ulong HashValue(ref Utf8JsonReader reader)
    {
        ulong hash;
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                hash = 1;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    ulong name = Hash(reader.ValueSpan);
                    reader.Read();
                    hash += Mix(name, HashValue(ref reader));
                }

                return hash;
            case JsonTokenType.StartArray:
                hash = 2;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    hash = Mix(hash, HashValue(ref reader));
                }

                return hash;
            default:
                return Mix((ulong)reader.TokenType, Hash(reader.ValueSpan));
        }
    }

    /// <summary>FNV-1a, because the usual hash codes of .NET are different in every start of the game.</summary>
    private static ulong Hash(ReadOnlySpan<byte> bytes)
    {
        ulong hash = 14695981039346656037;
        foreach (byte value in bytes)
        {
            hash = (hash ^ value) * 1099511628211;
        }

        return hash;
    }

    private static ulong Mix(ulong first, ulong second)
    {
        ulong hash = (first * 0x9E3779B97F4A7C15) ^ (second + 0x632BE59BD9B4E019 + (first >> 29));
        hash = (hash ^ (hash >> 32)) * 0xD6E8FEB86659FD93;
        return hash ^ (hash >> 32);
    }

    private static void RemoveOwnThings(JsonTypeInfo info)
    {
        if (info.Type != typeof(GameState))
        {
            return;
        }

        for (int index = info.Properties.Count - 1; index >= 0; index--)
        {
            if (OwnThings.Contains(info.Properties[index].Name))
            {
                info.Properties.RemoveAt(index);
            }
        }
    }
}
