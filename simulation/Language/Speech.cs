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

    private static readonly string[] Beginnings =
        ["bl", "br", "ch", "cl", "cr", "dr", "fl", "fr", "gl", "gr", "kn", "pl", "pr", "sc", "sh", "sk", "sl", "sm", "sn", "sp", "st", "sw", "th", "tr", "tw", "wh", "wr"];

    private static readonly string[] Ends =
        ["ch", "ck", "ct", "ff", "ft", "gh", "ld", "lf", "lk", "ll", "lp", "lt", "mp", "nd", "ng", "nk", "ns", "nt", "pt", "rd", "rk", "rm", "rn", "rs", "rt", "sh", "sk", "sp", "ss", "st", "th", "ts"];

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

    /// <param name="tokens">Tokens of a tokenizer. With them the noise consists of random tokens, like that of a real model.</param>
    public static string CreateNoise(Random random, int length, double symbolShare, IReadOnlyList<string>? tokens = null)
    {
        string text = "";
        while (text.Length < length)
        {
            bool isSymbol = random.NextDouble() < symbolShare;
            string? token = isSymbol || tokens is not { Count: > 0 } || random.Next(3) == 0 ? null : tokens[random.Next(tokens.Count)];
            text += token ?? (isSymbol ? Symbols[random.Next(Symbols.Length)] : Letters[random.Next(Letters.Length)]).ToString();
        }

        return text;
    }

    /// <param name="tokens">Tokens of a tokenizer. Those that can be pronounced are used as well.</param>
    public static string CreateSyllableWord(Random random, int syllables, IReadOnlyList<string>? tokens = null)
    {
        string word = "";
        for (int number = 0; number < syllables; number++)
        {
            string syllable = Syllables[random.Next(Syllables.Length)];
            for (int attempt = 0; attempt < 5 && tokens is { Count: > 0 }; attempt++)
            {
                string token = tokens[random.Next(tokens.Count)];
                if (token.Length is > 1 and < 7 && CanBePronounced(word + token))
                {
                    syllable = token;
                    break;
                }
            }

            word += syllable;
        }

        return word;
    }

    public static bool IsVowel(char letter) => "aeiouyAEIOUY".Contains(letter);

    public static int GetLongestConsonants(string word)
    {
        int longest = 0;
        int now = 0;
        foreach (char letter in word)
        {
            now = char.IsAsciiLetter(letter) && !IsVowel(letter) ? now + 1 : 0;
            longest = Math.Max(longest, now);
        }

        return longest;
    }

    /// <summary>Only letters, at least one vowel, no long groups of consonants or vowels, and a usual beginning and end.</summary>
    public static bool CanBePronounced(string word)
    {
        int first = word.TakeWhile(letter => !IsVowel(letter)).Count();
        int last = word.Reverse().TakeWhile(letter => !IsVowel(letter)).Count();
        return word.All(char.IsAsciiLetterLower) && first < word.Length && GetLongestConsonants(word) <= 2
            && (first < 2 || Beginnings.Contains(word[..first])) && (last < 2 || Ends.Contains(word[^last..]))
            && !Enumerable.Range(0, Math.Max(0, word.Length - 2)).Any(start => word.Skip(start).Take(3).All(IsVowel));
    }

    /// <param name="tokens">Tokens of the model that speaks. Small models then say random tokens instead of random letters.</param>
    public string Say(double stage, int length, Random random, IReadOnlyList<string>? tokens = null)
    {
        string[] known = [.. (tokens ?? []).Where(token => token.All(char.IsAsciiLetterLower))];
        var words = new List<string>();
        string previous = ".";
        string beforePrevious = "";
        for (int index = 0; index < length; index++)
        {
            // Part of the text already comes from the next stage, so progress is visible within a stage as well.
            int now = Math.Min(4, (int)stage + (random.NextDouble() < stage % 1 * 0.6 ? 1 : 0));
            string word = now switch
            {
                1 => CreateNoise(random, 2 + random.Next(5), 0.35, known),
                2 => CreateSyllableWord(random, 1 + random.Next(2), known),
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
