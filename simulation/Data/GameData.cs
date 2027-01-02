using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainYourAI.Simulation.Data;

/// <param name="Speed">GPU and board: speed of the model. CPU: its bonus. RAM: speed of the part of a model that lies in it.</param>
/// <param name="Watts">For a power supply: what the whole machine needs, because a good one loses less.</param>
/// <param name="Cools">Percent less heat, added to the value of the tier.</param>
public sealed record Brand(
    string Name, string Note, string Color, double Price, double Watts, double Speed, string Prefix, double Memory = 1, double Cools = 0);

/// <param name="Loss">Network unit: percent of speed that every further GPU module of a rack costs.</param>
public sealed record PartTier(
    string Name, double Price, double Memory, double Watts, double Provides, double Cools,
    int Slots, int Fits, int Search, double Answers, double Loss = 0);

/// <summary>How the next tier is made when the list is over: this is the endless part.</summary>
public sealed record TierGrowth(double Price, double Memory, double Watts, double Provides = 1, double Answers = 0, double Loss = 1);

public sealed record PartKind(string Id, string Name, string Tip, List<Brand> Brands, List<PartTier> Tiers, TierGrowth? Growth);

/// <summary>Which text the AI learns from. Supports: the biggest model this text is enough for when it is used alone.</summary>
public sealed record Dataset(
    string Id, string Name, string Kind, string TextGroup, double Price, double Supports,
    double UnlockedFrom, string? Tone, string Note);

/// <summary>What a model becomes, decided by the mix of its datasets.</summary>
/// <param name="FutureNames">Names of the endless datasets that follow after the written ones, {n} becomes a number.</param>
public sealed record ModelKind(string Id, string Name, double Value, List<string> Focuses, List<string>? FutureNames = null);

/// <summary>What the player can practise with a model. The stages say for which sizes it makes sense.</summary>
public sealed record Focus(string Id, string Name, int FromStage, int ToStage, string About);

public sealed record AiTest(string Name, string About, double Difficulty, string Focus);

/// <param name="NextWatts">Only in the last level of a list: each further level has so many times the watts...</param>
/// <param name="NextPrice">...and so many times the price.</param>
public sealed record GarageLevel(string Name, double Watts, double Price, double NextWatts = 1, double NextPrice = 1);

public sealed record PcPlace(double UnlockedFrom, double Price);

/// <summary>One size of the garage. Places for PCs are bought one by one, the racks for servers come with the garage.</summary>
public sealed record GarageSize(string Name, double UnlockedFrom, double Price, int PcPlaces, int ServerPlaces);

/// <summary>How many tokens fit into a tokenizer and how a model searches for them.</summary>
/// <param name="StartLimit">Limit with StartMemory, grows with (memory / StartMemory) ^ Exponent up to MaxLimit.</param>
/// <param name="SearchTimes">How long one attempt takes, sorted from fast to slow models. Even faster models need proportionally less.</param>
/// <param name="ChancePerTenfold">So much worse is a model that has a tenth of the parameters of the biggest one.</param>
/// <param name="BestChoices">The biggest model takes one of so many best tokens, the weakest one of WorstChoices.</param>
/// <param name="MultiTokenStep">Every so many possible tokens in the limit adds one more potential token per search attempt.</param>
public sealed record TokenBalance(
    double StartLimit, double StartMemory, double Exponent, int MaxLimit,
    List<SearchTime> SearchTimes,
    double BestChance, double WorstChance, double ChancePerTenfold, int BestChoices, int WorstChoices,
    int MultiTokenStep = 200);

/// <summary>A point of the curve for the token search: a model with this many tokens per second needs so long for one attempt.</summary>
public sealed record SearchTime(double Speed, double Seconds);

/// <summary>All numbers of the game, from balance.json, hardware.json and datasets.json in game/data.</summary>
public sealed record Balance(
    double StartMoney, double DeliverySeconds, double DownloadSeconds, double SellShare, double RamSlower,
    double HalfLife, double Floor, List<PartKind> Parts, List<Dataset> Datasets, List<ModelKind> Kinds,
    List<Focus> Focuses, List<AiTest> Tests, List<GarageLevel> Fuses, List<GarageLevel> Coolings, List<PcPlace> Places,
    List<PartKind> ServerParts, List<GarageSize> Garages, TokenBalance Tokens);

public sealed record RatingItem(string Prompt, string Good, string Medium, string Bad);

/// <summary>Everything that is read from game/data. The caller decides how files are read, Godot reads them from the pack.</summary>
public sealed class GameData
{
    public const string FutureId = "future";

    /// <summary>The kind of all models and datasets without a special field.</summary>
    public const string GeneralKind = "general";

    private const double FutureSize = 8;
    private const double FuturePrice = 3.95;

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public required Balance Balance { get; init; }

    public required IReadOnlyDictionary<string, List<RatingItem>> RatingItems { get; init; }

    public required IReadOnlyList<string> Sentences { get; init; }

    /// <summary>Texts for the tokenizer by text group of the datasets.</summary>
    public required IReadOnlyDictionary<string, List<string>> DatasetTexts { get; init; }

    public required IReadOnlyDictionary<string, List<string>> Tones { get; init; }

    public required string Corpus { get; init; }

    /// <summary>Files that are missing are left out, so the rules also work without all texts.</summary>
    public static GameData Load(Func<string, string?> readFile)
    {
        Balance balance = ReadBalance(readFile);
        var items = new Dictionary<string, List<RatingItem>>();
        foreach (Focus focus in balance.Focuses)
        {
            if (Read<FocusFile>(readFile($"content/focus_{focus.Id}.json")) is { } file)
            {
                items[focus.Id] = file.Items;
            }
        }

        return new GameData
        {
            Balance = balance,
            RatingItems = items,
            Sentences = Read<SentenceFile>(readFile("content/sentences.json"))?.Sentences ?? ["The cat sleeps on the warm roof."],
            DatasetTexts = AddAnswers(Read<Dictionary<string, List<string>>>(readFile("content/dataset_texts.json")) ?? [], items, balance),
            Tones = Read<Dictionary<string, List<string>>>(readFile("content/tones.json")) ?? [],
            Corpus = readFile("content/corpus.txt") ?? "the cat sleeps on the roof . the dog eats the bread .",
        };
    }

    /// <param name="form">One of <see cref="Hardware.PartForms"/>.</param>
    public PartKind GetKind(string kind, string form = Hardware.PartForms.Pc) =>
        (form == Hardware.PartForms.Server ? Balance.ServerParts : Balance.Parts).First(part => part.Id == kind);

    /// <summary>
    /// After the last dataset of the list there is always a next one, for every kind: "future0", "future1" and so on for
    /// General, "code_future0" and so on for the others.
    /// </summary>
    public Dataset GetDataset(string id)
    {
        int start = id.LastIndexOf(FutureId, StringComparison.Ordinal);
        if (start < 0 || !int.TryParse(id[(start + FutureId.Length)..], NumberStyles.None, CultureInfo.InvariantCulture, out int index))
        {
            return Balance.Datasets.First(dataset => dataset.Id == id);
        }

        string kind = start == 0 ? GeneralKind : id[..(start - 1)];
        Dataset last = Balance.Datasets.Last(dataset => dataset.Kind == kind);
        return last with
        {
            Id = id,
            Name = GetFutureName(GetModelKind(kind), index),
            Supports = last.Supports * Math.Pow(FutureSize, index + 1),
            Price = last.Price * Math.Pow(FuturePrice, index + 1),
            UnlockedFrom = last.UnlockedFrom * Math.Pow(FutureSize, index + 1),
            Note = "",
        };
    }

    public static string GetFutureId(string kind, int index) =>
        (kind == GeneralKind ? "" : kind + "_") + FutureId + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>All datasets that can be bought with a best model of this size, also the endless ones of every kind.</summary>
    public IReadOnlyList<Dataset> GetUnlockedDatasets(double bestParameters)
    {
        var unlocked = Balance.Datasets.Where(dataset => bestParameters >= dataset.UnlockedFrom).ToList();
        foreach (string kind in Balance.Datasets.Select(dataset => dataset.Kind).Distinct())
        {
            for (int index = 0; GetDataset(GetFutureId(kind, index)) is var next && bestParameters >= next.UnlockedFrom; index++)
            {
                unlocked.Add(next);
            }
        }

        return unlocked;
    }

    private static string GetFutureName(ModelKind kind, int index)
    {
        if (kind.FutureNames is not { Count: > 0 } names)
        {
            return $"{kind.Name} Texts of Year {index + 1}";
        }

        int round = index / names.Count;
        string name = names[index % names.Count].Replace("{n}", (index + 2).ToString(CultureInfo.InvariantCulture));
        return round == 0 ? name : $"{name}, Part {round + 1}";
    }

    public ModelKind GetModelKind(string id) => Balance.Kinds.First(kind => kind.Id == id);

    public Focus GetFocus(string id) => Balance.Focuses.First(focus => focus.Id == id);

    public AiTest GetTest(string name) => Balance.Tests.First(test => test.Name == name);

    /// <summary>
    /// The datasets also contain texts like the ones the models write later. Otherwise the tokens found in them would
    /// hardly occur in the answers, and the measured speed of a tokenizer would be wrong.
    /// </summary>
    private static Dictionary<string, List<string>> AddAnswers(
        Dictionary<string, List<string>> texts, Dictionary<string, List<RatingItem>> items, Balance balance)
    {
        const int lineLetters = 60;
        string[] special = [.. balance.Kinds.SelectMany(kind => kind.Focuses)];
        string[] generalGroups = [.. balance.Datasets.Where(dataset => dataset.Kind == GeneralKind).Select(dataset => dataset.TextGroup).Distinct()];
        var kindByGroup = balance.Datasets
            .GroupBy(dataset => dataset.TextGroup)
            .ToDictionary(group => group.Key, group => group.First().Kind);
        var generalItems = items.Where(entry => !special.Contains(entry.Key)).OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .SelectMany(entry => entry.Value).ToList();
        foreach ((string group, List<string> lines) in texts)
        {
            int generalIndex = Array.IndexOf(generalGroups, group);
            string kindId = kindByGroup.GetValueOrDefault(group, group);
            // Wrong answers as well, otherwise long tokens would only occur in the good ones and give them away.
            IEnumerable<RatingItem> chosenItems = generalIndex >= 0
                ? generalItems.Where((_, number) => number % generalGroups.Length == generalIndex)
                : balance.Kinds.Where(kind => kind.Id == kindId).SelectMany(kind => kind.Focuses)
                    .SelectMany(focus => items.GetValueOrDefault(focus, []));

            IEnumerable<string> answers = chosenItems.SelectMany(item => new[] { item.Good, item.Medium, item.Bad });
            bool keepCodeStyle = kindId == "code";
            foreach (string answer in answers.ToArray())
            {
                string line = "";
                foreach (string word in answer.Split(' '))
                {
                    // Punctuation at the end of a word would only get in the way while searching.
                    line += (line.Length > 0 ? " " : "") + (keepCodeStyle ? word : word.Trim('.', ',', '!', '?', ':', '"').ToLowerInvariant());
                    if (line.Length >= lineLetters)
                    {
                        lines.Add(line);
                        line = "";
                    }
                }
            }
        }

        return texts;
    }

    /// <summary>The numbers are spread over three files, together they are one object.</summary>
    private static Balance ReadBalance(Func<string, string?> readFile)
    {
        var all = new JsonObject();
        foreach (string file in new[] { "balance.json", "hardware.json", "datasets.json" })
        {
            JsonNode part = JsonNode.Parse(readFile(file) ?? throw new InvalidDataException($"{file} is missing"))!;
            foreach ((string name, JsonNode? value) in part.AsObject())
            {
                all[name] = value?.DeepClone();
            }
        }

        return all.Deserialize<Balance>(Options)!;
    }

    private static T? Read<T>(string? json) where T : class => json == null ? null : JsonSerializer.Deserialize<T>(json, Options);

    private sealed record FocusFile(string Id, List<RatingItem> Items);

    private sealed record SentenceFile(List<string> Sentences);
}
