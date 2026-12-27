using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Simulation.Language;

/// <summary>What an AI says at its stage: from random characters to sentences of a small word model.</summary>
public sealed class Speech
{
    public static readonly IReadOnlyList<(string Name, double From)> Stages =
        [("Noise", 1e3), ("Syllables", 5e4), ("Words", 1e6), ("Sentences", 3e7), ("Conversation", 1e9), ("Genius", 3e10)];

    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Symbols = "#;:%&?+0123456789";

    private static readonly string[] Syllables =
        ["the", "ing", "er", "ro", "stro", "wan", "ea", "ts", "bre", "ad", "co", "ld", "mo", "on", "la", "mp", "ki", "ch", "en", "is", "ba", "lu", "ter", "ma", "ni"];

    private readonly string[] _words;
    private readonly Dictionary<string, List<string>> _following = [];
    private readonly Dictionary<(string, string), List<string>> _followingTwo = [];

    public Speech(GameData data)
    {
        _words = data.Corpus.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (int index = 0; index + 1 < _words.Length; index++)
        {
            Add(_following, _words[index], _words[index + 1]);
            if (index + 2 < _words.Length)
            {
                Add(_followingTwo, (_words[index], _words[index + 1]), _words[index + 2]);
            }
        }
    }

    /// <summary>1.0 is the start of stage 1, 2.5 the middle between stage 2 and 3.</summary>
    public static double GetStage(double parameters)
    {
        for (int index = Stages.Count - 1; index >= 0; index--)
        {
            if (parameters >= Stages[index].From)
            {
                double end = index + 1 < Stages.Count ? Stages[index + 1].From : 1e12;
                return Math.Min(6.99, index + 1 + Math.Log(parameters / Stages[index].From) / Math.Log(end / Stages[index].From));
            }
        }

        return 1;
    }

    public static string CreateNoise(Random random, int length, double symbolShare)
    {
        return string.Concat(Enumerable.Range(0, length).Select(_ =>
            random.NextDouble() < symbolShare ? Symbols[random.Next(Symbols.Length)] : Letters[random.Next(Letters.Length)]));
    }

    public static string CreateSyllableWord(Random random, int syllables)
    {
        return string.Concat(Enumerable.Range(0, syllables).Select(_ => Syllables[random.Next(Syllables.Length)]));
    }

    public string Say(double stage, int length, Random random)
    {
        var words = new List<string>();
        string previous = ".";
        string beforePrevious = "";
        for (int index = 0; index < length; index++)
        {
            // Part of the text already comes from the next stage, so progress is visible within a stage as well.
            int now = Math.Min(4, (int)stage + (random.NextDouble() < stage % 1 * 0.6 ? 1 : 0));
            string word = now switch
            {
                1 => CreateNoise(random, 2 + random.Next(5), 0.35),
                2 => CreateSyllableWord(random, 1 + random.Next(2)),
                3 => Pick(random, random.NextDouble() < 0.35 ? _following.GetValueOrDefault(previous) : null),
                _ => Pick(random, _followingTwo.GetValueOrDefault((beforePrevious, previous)) ?? _following.GetValueOrDefault(previous)),
            };
            if (word == "." && (index == 0 || now < 4))
            {
                word = "the";
            }

            words.Add(word);
            beforePrevious = previous;
            previous = word;
            if (word == "." && index > 4)
            {
                break;
            }

            // A sentence may run on until it ends, but not forever.
            if (now == 4 && index == length - 1 && length < 18)
            {
                length++;
            }
        }

        string text = string.Join(' ', words).Replace(" .", ".");
        return stage >= 4 ? Capitalize(text) : text;
    }

    private static string Capitalize(string text)
    {
        string[] sentences = text.TrimEnd('.').Split(". ", StringSplitOptions.RemoveEmptyEntries);
        return string.Join(". ", sentences.Select(sentence => char.ToUpperInvariant(sentence[0]) + sentence[1..])) + ".";
    }

    private string Pick(Random random, List<string>? candidates)
    {
        return candidates == null ? _words[random.Next(_words.Length)] : candidates[random.Next(candidates.Count)];
    }

    private static void Add<TKey>(Dictionary<TKey, List<string>> lists, TKey key, string value) where TKey : notnull
    {
        if (!lists.TryGetValue(key, out List<string>? list))
        {
            lists[key] = list = [];
        }

        list.Add(value);
    }
}
