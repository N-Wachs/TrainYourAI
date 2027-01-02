using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Simulation.Language;

/// <summary>Unlockable tokenizer architectures as total machine memory grows.</summary>
public enum TokenizerGen
{
    Subword = 1,
    Phrase = 2,
    Macro = 3,
}

/// <summary>A tokenizer the player has trained: a list of letter groups or phrases that count as one token.</summary>
public sealed class Tokenizer
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public List<string> Tokens { get; set; } = [];

    /// <summary>The datasets its texts come from.</summary>
    public List<string> DatasetIds { get; set; } = [];
}

/// <summary>A possible new token.</summary>
/// <param name="Saved">So many tokens fewer the texts would need with it, as a share of all tokens now.</param>
/// <param name="Cost">How many slots this token occupies in the tokenizer (1 to 20 based on corpus frequency).</param>
public readonly record struct TokenCandidate(string Token, double Saved, int Cost = 1);

/// <summary>Splits texts with the tokens of a tokenizer and measures how good they are.</summary>
public sealed partial class TokenizerRules(GameData data)
{
    public const int PhraseGenLimit = 150;
    public const int MacroGenLimit = 600;
    public const int MaxTokenCost = 20;

    private const double MinWeightedCoverage = 0.0012;
    private const double FullCostCoverage = 0.024;

    private readonly ConditionalWeakTable<TokenIndex, ConcurrentDictionary<string, double>> _measured = [];
    private readonly ConcurrentDictionary<string, TextCorpus> _corpora = [];

    public static TokenizerGen GetGen(int tokenLimit) =>
        tokenLimit >= MacroGenLimit ? TokenizerGen.Macro
        : tokenLimit >= PhraseGenLimit ? TokenizerGen.Phrase
        : TokenizerGen.Subword;

    public static int GetMaxPhraseWords(TokenizerGen gen) => gen switch
    {
        TokenizerGen.Macro => 4,
        TokenizerGen.Phrase => 2,
        _ => 1,
    };

    public static int GetMaxPhraseChars(TokenizerGen gen) => gen switch
    {
        TokenizerGen.Macro => 32,
        TokenizerGen.Phrase => 18,
        _ => 0,
    };

    public static string GetGenName(TokenizerGen gen) => gen switch
    {
        TokenizerGen.Macro => "Gen 3 - Macro",
        TokenizerGen.Phrase => "Gen 2 - Phrase",
        _ => "Gen 1 - Subword",
    };

    /// <summary>Capital letters make no difference. The longest known token wins, so a token can be deleted without breaking longer ones.</summary>
    public static List<string> Split(string word, IReadOnlyCollection<string> tokens) => Split(word, TokenIndex.Get(tokens));

    /// <summary>A whole answer as the tokens in which a model writes it. The space belongs to the token after it.</summary>
    public static List<string> SplitText(string text, IReadOnlyCollection<string> tokens)
    {
        TokenIndex index = TokenIndex.Get(tokens);
        var parts = new List<string>();
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int wordIndex = 0; wordIndex < words.Length;)
        {
            if (index.HasPhrases && TryMatchPhrase(words, wordIndex, index, out int matchedWords, out string phrase))
            {
                parts.Add(parts.Count > 0 ? " " + phrase : phrase);
                wordIndex += matchedWords;
                continue;
            }

            List<string> split = Split(words[wordIndex], index);
            if (parts.Count > 0 && split.Count > 0)
            {
                split[0] = " " + split[0];
            }

            parts.AddRange(split);
            wordIndex++;
        }

        return parts;
    }

    /// <summary>Counts tokens exactly like <see cref="SplitText"/> without allocating token strings.</summary>
    public static int CountTextParts(string text, IReadOnlyCollection<string> tokens)
    {
        TokenIndex index = TokenIndex.Get(tokens);
        if (!index.HasPhrases)
        {
            int simple = 0;
            for (int pos = 0; pos < text.Length;)
            {
                if (text[pos] == ' ')
                {
                    pos++;
                    continue;
                }

                int end = text.IndexOf(' ', pos);
                if (end < 0)
                {
                    end = text.Length;
                }

                simple += index.CountParts(text.AsSpan(pos, end - pos));
                pos = end;
            }

            return simple;
        }

        TextLine parsed = ParseLine(text);
        int count = 0;
        for (int wordIndex = 0; wordIndex < parsed.WordCount;)
        {
            int matched = FindPhraseWordCount(parsed, wordIndex, index);
            if (matched > 1)
            {
                count++;
                wordIndex += matched;
            }
            else
            {
                count += index.CountParts(parsed.GetWordSpan(wordIndex));
                wordIndex++;
            }
        }

        return count;
    }

    /// <summary>Splits a line into display segments for <see cref="TokenPage"/>: either a single phrase token or a split word.</summary>
    public static List<List<string>> SplitLineSegments(string line, IReadOnlyCollection<string> tokens)
    {
        TokenIndex index = TokenIndex.Get(tokens);
        string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var segments = new List<List<string>>(words.Length);
        for (int wordIndex = 0; wordIndex < words.Length;)
        {
            if (index.HasPhrases && TryMatchPhrase(words, wordIndex, index, out int matchedWords, out string phrase))
            {
                segments.Add([phrase]);
                wordIndex += matchedWords;
            }
            else
            {
                segments.Add(Split(words[wordIndex], index));
                wordIndex++;
            }
        }

        return segments;
    }

    /// <summary>
    /// Average letters per token in the texts of a group, 1 without any tokens. This is how much faster a model answers.
    /// </summary>
    public double MeasureGroup(IReadOnlyList<string> tokens, string group)
    {
        if (tokens.Count == 0 || !data.DatasetTexts.ContainsKey(group))
        {
            return 1;
        }

        TokenIndex index = TokenIndex.Get(tokens);
        return _measured.GetOrCreateValue(index).GetOrAdd(group, _ =>
        {
            TextCorpus corpus = GetCorpus(group);
            int parts;
            if (!index.HasPhrases)
            {
                parts = corpus.Words.Sum(entry => entry.Times * index.CountParts(entry.Word));
            }
            else
            {
                var wordParts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                parts = 0;
                foreach (TextLine line in corpus.Lines)
                {
                    for (int wordIndex = 0; wordIndex < line.WordCount;)
                    {
                        int matched = FindPhraseWordCount(line, wordIndex, index);
                        if (matched > 1)
                        {
                            parts++;
                            wordIndex += matched;
                        }
                        else
                        {
                            string word = line.Words[wordIndex];
                            if (!wordParts.TryGetValue(word, out int count))
                            {
                                count = index.CountParts(word);
                                wordParts[word] = count;
                            }

                            parts += count;
                            wordIndex++;
                        }
                    }
                }
            }

            return parts == 0 ? 1 : (double)corpus.Letters / parts;
        });
    }

    /// <summary>The same for a mix of datasets. A tokenizer made for code helps little with cooking recipes.</summary>
    public double MeasureMix(IReadOnlyList<string> tokens, IReadOnlyDictionary<string, double> mix)
    {
        double total = mix.Values.Sum();
        return total <= 0 ? 1 : mix.Sum(entry => entry.Value / total * MeasureGroup(tokens, data.GetDataset(entry.Key).TextGroup));
    }

    /// <summary>
    /// Slot cost of a token (1 to 20) based on its raw corpus coverage in these datasets.
    /// High-frequency tokens like "the" occupy up to 20 slots; rare tokens occupy 1 slot.
    /// </summary>
    public int GetTokenCost(string token, IEnumerable<string> datasetIds) =>
        GetTokenCost(token, GetCorpora(datasetIds));

    /// <summary>Total slots occupied by all tokens in this tokenizer.</summary>
    public int GetUsedSlots(IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds)
    {
        if (tokens.Count == 0)
        {
            return 0;
        }

        TextCorpus[] corpora = GetCorpora(datasetIds);
        int sum = 0;
        foreach (string token in tokens)
        {
            sum += GetTokenCost(token, corpora);
        }

        return sum;
    }

    /// <summary>Starts at StartLimit and grows with memory up to MaxLimit. The numbers are in balance.json.</summary>
    public int GetTokenLimit(double memory)
    {
        TokenBalance balance = data.Balance.Tokens;
        double limit = balance.StartLimit * Math.Pow(Math.Max(0, memory) / balance.StartMemory, balance.Exponent);
        return (int)Math.Floor(Math.Clamp(limit, balance.StartLimit, balance.MaxLimit) + 1e-9);
    }

    internal int GetTokenCost(string token, TextCorpus[] corpora)
    {
        if (string.IsNullOrEmpty(token) || corpora.Length == 0)
        {
            return 1;
        }

        int letterLength = CountLetters(token);
        if (letterLength <= 1)
        {
            return 1;
        }

        long totalHits = 0;
        long totalLetters = 0;
        foreach (TextCorpus corpus in corpora)
        {
            totalLetters += corpus.Letters;
            totalHits += corpus.GetRawHits(token);
        }

        double splitWeight = (letterLength - 1) * (letterLength == 2 ? 0.30 : 1.0);
        double coverage = totalLetters > 0 ? totalHits * splitWeight / totalLetters : 0;
        if (coverage <= MinWeightedCoverage)
        {
            return 1;
        }

        double scaled = Math.Pow(Math.Clamp(coverage / FullCostCoverage, 0, 1), 0.85);
        return Math.Clamp(1 + (int)Math.Round(scaled * (MaxTokenCost - 1)), 1, MaxTokenCost);
    }

    private static int CountLetters(string token)
    {
        int letters = 0;
        foreach (char ch in token)
        {
            if (ch != ' ')
            {
                letters++;
            }
        }

        return letters;
    }

    private static bool TryMatchPhrase(string[] words, int start, TokenIndex index, out int matchedWords, out string phrase)
    {
        int max = Math.Min(index.MaxPhraseWords, words.Length - start);
        for (int count = max; count >= 2; count--)
        {
            string candidate = string.Join(' ', words, start, count);
            if (index.ContainsPhrase(candidate))
            {
                matchedWords = count;
                phrase = candidate;
                return true;
            }
        }

        matchedWords = 0;
        phrase = "";
        return false;
    }

    private static int FindPhraseWordCount(TextLine line, int startWord, TokenIndex index)
    {
        int max = Math.Min(index.MaxPhraseWords, line.WordCount - startWord);
        for (int count = max; count >= 2; count--)
        {
            if (index.ContainsPhrase(line.GetPhraseSpan(startWord, count)))
            {
                return count;
            }
        }

        return 1;
    }

    private static List<string> Split(string word, TokenIndex index)
    {
        var parts = new List<string>();
        for (int position = 0; position < word.Length;)
        {
            int length = index.FindLength(word.AsSpan(position));
            parts.Add(word.Substring(position, length));
            position += length;
        }

        return parts;
    }

    /// <summary>Every group only once, also if several datasets use it.</summary>
    private TextCorpus[] GetCorpora(IEnumerable<string> datasetIds) =>
        [.. datasetIds.Select(id => data.GetDataset(id).TextGroup).Distinct().Select(GetCorpus)];

    private TextCorpus GetCorpus(string group) => _corpora.GetOrAdd(group, _ =>
    {
        List<string> rawLines = data.DatasetTexts.GetValueOrDefault(group, []);
        TextLine[] lines = [.. rawLines.Select(ParseLine).Where(line => line.WordCount > 0)];
        (string Word, int Times)[] words =
        [
            .. lines.SelectMany(line => line.Words)
                .GroupBy(word => word, StringComparer.OrdinalIgnoreCase)
                .Select(same => (same.Key, same.Count())),
        ];
        int letters = words.Sum(entry => entry.Word.Length * entry.Times);
        return new TextCorpus(words, lines, letters);
    });

    private static TextLine ParseLine(string raw)
    {
        string[] words = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return new TextLine("", [], [], []);
        }

        string text = string.Join(' ', words);
        int[] starts = new int[words.Length];
        int[] ends = new int[words.Length];
        int pos = 0;
        for (int index = 0; index < words.Length; index++)
        {
            starts[index] = pos;
            pos += words[index].Length;
            ends[index] = pos;
            pos++;
        }

        return new TextLine(text, words, starts, ends);
    }
}
