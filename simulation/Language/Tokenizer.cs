using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Online;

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

    internal sealed class TextLine(string text, string[] words, int[] starts, int[] ends)
    {
        public string Text { get; } = text;

        public string[] Words { get; } = words;

        public int WordCount => Words.Length;

        public ReadOnlySpan<char> GetWordSpan(int index) => Text.AsSpan(starts[index], ends[index] - starts[index]);

        public ReadOnlySpan<char> GetPhraseSpan(int startWord, int wordCount) =>
            Text.AsSpan(starts[startWord], ends[startWord + wordCount - 1] - starts[startWord]);
    }

    /// <summary>Prepared lines, unique word counts, and cached raw token frequencies for one dataset text group.</summary>
    internal sealed class TextCorpus((string Word, int Times)[] words, TextLine[] lines, int letters)
    {
        private readonly ConcurrentDictionary<string, int> _rawHits = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<int, (string Word, int Times)[]>? _byBigram;
        private Dictionary<string, int[]>? _linesByFirstWord;

        public (string Word, int Times)[] Words { get; } = words;

        public TextLine[] Lines { get; } = lines;

        public int Letters { get; } = letters;

        public int GetRawHits(string token) => _rawHits.GetOrAdd(token, CountRawHits);

        private int CountRawHits(string token)
        {
            if (token.Contains(' '))
            {
                int space = token.IndexOf(' ');
                string firstWord = token[..space];
                Dictionary<string, int[]> byFirst = _linesByFirstWord ??= BuildLinesByFirstWord();
                if (!byFirst.TryGetValue(firstWord, out int[]? lineIndices))
                {
                    return 0;
                }

                int phraseWords = TokenIndex.CountWords(token);
                int hits = 0;
                foreach (int lineIndex in lineIndices)
                {
                    TextLine line = Lines[lineIndex];
                    for (int wordIndex = 0; wordIndex + phraseWords <= line.WordCount;)
                    {
                        if (line.GetPhraseSpan(wordIndex, phraseWords).Equals(token, StringComparison.OrdinalIgnoreCase))
                        {
                            hits++;
                            wordIndex += phraseWords;
                        }
                        else
                        {
                            wordIndex++;
                        }
                    }
                }

                return hits;
            }

            if (token.Length < 2)
            {
                return 0;
            }

            Dictionary<int, (string Word, int Times)[]> byBigram = _byBigram ??= BuildBigramIndex();
            int key = MakeBigramKey(token[0], token[1]);
            if (!byBigram.TryGetValue(key, out (string Word, int Times)[]? bucket))
            {
                return 0;
            }

            int sum = 0;
            ReadOnlySpan<char> needle = token.AsSpan();
            foreach ((string word, int times) in bucket)
            {
                if (word.Length < needle.Length)
                {
                    continue;
                }

                ReadOnlySpan<char> span = word.AsSpan();
                int occurrences = 0;
                int offset = 0;
                while (offset + needle.Length <= span.Length)
                {
                    int found = span[offset..].IndexOf(needle, StringComparison.OrdinalIgnoreCase);
                    if (found < 0)
                    {
                        break;
                    }

                    occurrences++;
                    offset += found + needle.Length;
                }

                sum += occurrences * times;
            }

            return sum;
        }

        private Dictionary<int, (string Word, int Times)[]> BuildBigramIndex()
        {
            var map = new Dictionary<int, List<(string Word, int Times)>>();
            var seen = new HashSet<int>();
            foreach ((string word, int times) in Words)
            {
                if (word.Length < 2)
                {
                    continue;
                }

                seen.Clear();
                for (int i = 0; i + 1 < word.Length; i++)
                {
                    int key = MakeBigramKey(word[i], word[i + 1]);
                    if (seen.Add(key))
                    {
                        if (!map.TryGetValue(key, out List<(string Word, int Times)>? list))
                        {
                            list = [];
                            map[key] = list;
                        }

                        list.Add((word, times));
                    }
                }
            }

            return map.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray());
        }

        private Dictionary<string, int[]> BuildLinesByFirstWord()
        {
            var map = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int lineIndex = 0; lineIndex < Lines.Length; lineIndex++)
            {
                seen.Clear();
                string[] lineWords = Lines[lineIndex].Words;
                for (int wordIndex = 0; wordIndex + 1 < lineWords.Length; wordIndex++)
                {
                    if (seen.Add(lineWords[wordIndex]))
                    {
                        if (!map.TryGetValue(lineWords[wordIndex], out List<int>? list))
                        {
                            list = [];
                            map[lineWords[wordIndex]] = list;
                        }

                        list.Add(lineIndex);
                    }
                }
            }

            return map.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        }

        private static int MakeBigramKey(char a, char b) => (char.ToLowerInvariant(a) << 16) | char.ToLowerInvariant(b);
    }
}

public readonly record struct TokenPlace(int Word, int Index);

/// <summary>
/// The page on which the player searches for tokens: choose two neighbours, then find all other places where they occur.
/// When most of them are found, the pair becomes a token of the tokenizer. Big tokenizers can also search for whole words
/// and multi-word phrases across spaces (Gen 2 / Gen 3).
/// </summary>
public sealed partial class TokenPage
{
    private const int TextLetters = 250;
    private const double SnapShare = 0.8;
    private const double ComboSeconds = 2;
    private const int ComboGift = 4;

    private readonly GameData _data;
    private readonly Random _random;
    private readonly Func<TokenizerGen> _getGen;
    private readonly Func<string, int> _getTokenCost;
    private readonly Func<int> _getFreeSlots;
    private double _sinceHit = 99;
    private double _search;

    /// <summary>A new token was found meanwhile, but the text is only split again when nothing can get lost.</summary>
    private bool _isOutdated;

    public TokenPage(
        GameData data,
        Tokenizer tokenizer,
        Random random,
        Func<TokenizerGen>? getGen = null,
        Func<string, int>? getTokenCost = null,
        Func<int>? getFreeSlots = null)
        : this(data, tokenizer, random, getGen, getTokenCost, getFreeSlots, null)
    {
        ShowNewText();
    }

    private TokenPage(
        GameData data,
        Tokenizer tokenizer,
        Random random,
        Func<TokenizerGen>? getGen,
        Func<string, int>? getTokenCost,
        Func<int>? getFreeSlots,
        Action<GameCommand>? send)
    {
        _data = data;
        _random = random;
        _getGen = getGen ?? (() => TokenizerGen.Subword);
        _getTokenCost = getTokenCost ?? (_ => 1);
        _getFreeSlots = getFreeSlots ?? (() => int.MaxValue);
        Tokenizer = tokenizer;
        _send = send;
    }

    public Tokenizer Tokenizer { get; }

    /// <summary>Every word or merged phrase as its tokens.</summary>
    public List<List<string>> Words { get; } = [];

    public int LetterCount { get; private set; }

    public int TokenCount => Words.Sum(word => word.Count);

    /// <summary>The first token of a new pair, the player still has to click its neighbour.</summary>
    public TokenPlace? Selected { get; private set; }

    public (string First, string Second)? Pair { get; private set; }

    /// <summary>True when Pair joins two adjacent whole-word/phrase tokens across a space (Gen 2 / Gen 3).</summary>
    public bool IsPhrasePair { get; private set; }

    /// <summary>The whole word the player searches for instead of a pair.</summary>
    public string? MarkedWord { get; private set; }

    /// <summary>What becomes a token when enough places are found, null while nothing is searched for.</summary>
    public string? Target => Pair is { } pair ? (IsPhrasePair ? $"{pair.First} {pair.Second}" : pair.First + pair.Second) : MarkedWord;

    public int Hits { get; private set; }

    public int OpenPlaces => FindPlaces().Count;

    public int Combo { get; private set; }

    /// <summary>Changes with everything that changes the picture.</summary>
    public int Version { get; private set; }

    /// <summary>Joined by the last click or by the computer, for the animation.</summary>
    public List<TokenPlace> Newest { get; } = [];

    public TokenPlace? Wrong { get; private set; }

    /// <summary>Set when the player clicked a candidate that costs more slots than are free.</summary>
    public (string Token, int Cost, int FreeSlots)? TooExpensive { get; private set; }

    /// <summary>The token that was completed last and how often it was found.</summary>
    public (string Token, int Count)? LastCompleted { get; private set; }

    public event Action<string>? Completed;

    public event Action<bool>? Clicked;

    /// <summary>True if two places can be merged as a pair (either inside one word or across a space in Gen 2+).</summary>
    public bool AreNeighbours(TokenPlace a, TokenPlace b)
    {
        if (a == b)
        {
            return false;
        }

        if (a.Word == b.Word)
        {
            return Math.Abs(a.Index - b.Index) == 1;
        }

        return CanMergeAcrossSpace(a, b, out _, out _);
    }

    public void ShowNewText()
    {
        if (_send != null)
        {
            _send(new ShowNewText(Tokenizer.Id, TextNumber));
            return;
        }

        Cancel();
        LastCompleted = null;
        TooExpensive = null;
        var lines = Tokenizer.DatasetIds
            .Select(id => _data.GetDataset(id).TextGroup)
            .Distinct()
            .SelectMany(group => _data.DatasetTexts.GetValueOrDefault(group, []))
            .ToArray();
        _random.Shuffle(lines);
        Words.Clear();
        LetterCount = 0;
        foreach (string line in lines)
        {
            if (LetterCount > TextLetters - 20)
            {
                break;
            }

            List<List<string>> segments = TokenizerRules.SplitLineSegments(line, Tokenizer.Tokens);
            foreach (List<string> segment in segments)
            {
                Words.Add(segment);
                LetterCount += segment.Sum(part => part.Count(ch => ch != ' '));
            }
        }

        _isOutdated = false;
        TextNumber++;
        Version++;
    }

    /// <summary>Splits the text again, needed after a token was deleted.</summary>
    public void Refresh()
    {
        Cancel();
        SplitAgain();
    }

    /// <summary>
    /// The tokens were changed by a model. The text shows it at once, but a search of the player always goes on undisturbed,
    /// then the text only changes after it.
    /// </summary>
    public void ShowFoundToken()
    {
        _isOutdated = true;
        UpdateText();
    }

    /// <param name="hasRoom">False if the tokenizer has no free slots at all.</param>
    public void Click(TokenPlace place, bool hasRoom)
    {
        Version++;
        Wrong = null;
        TooExpensive = null;
        List<string> word = Words[place.Word];
        if (Target != null)
        {
            TokenPlace? start = FindStart(place);
            if (start is not { } hit)
            {
                Combo = 0;
                Wrong = place;
                Clicked?.Invoke(false);
                _send?.Invoke(new ClickPlace(Tokenizer.Id, place, Target, false));
                return;
            }

            if (_send != null)
            {
                Clicked?.Invoke(true);
                _send(new ClickPlace(Tokenizer.Id, place, Target, true));
                return;
            }

            CountCombo();
            Clicked?.Invoke(true);
            JoinWithGift(hit);
        }
        else if (!hasRoom)
        {
            Selected = null;
        }
        else if (Selected is { } selected && selected.Word == place.Word && Math.Abs(selected.Index - place.Index) == 1)
        {
            ChooseWordPair(place with { Index = Math.Min(place.Index, selected.Index) });
        }
        else if (Selected is { } phraseSel && CanMergeAcrossSpace(phraseSel, place, out int firstWord, out _))
        {
            ChoosePhrasePair(firstWord);
        }
        else
        {
            bool canSelect = word.Count >= 2 || CanStartPhraseFrom(place);
            Selected = !canSelect || Selected == place ? null : place;
        }
    }

    private void CountCombo()
    {
        Combo = _sinceHit < ComboSeconds ? Combo + 1 : 1;
        _sinceHit = 0;
        Newest.Clear();
    }

    private void JoinWithGift(TokenPlace hit)
    {
        Join(hit);
        if (Target != null && Combo % ComboGift == 0)
        {
            FindOne();
        }
    }

    /// <summary>Marks a whole word in one go, then its other places are searched like those of a pair.</summary>
    /// <returns>False if the word is already one token, does not fit in free slots, or if the player is still searching.</returns>
    public bool ChooseWord(int wordIndex)
    {
        UpdateText();
        TooExpensive = null;
        if (Target != null || Words[wordIndex].Count < 2)
        {
            return false;
        }

        string candidate = string.Concat(Words[wordIndex]);
        int cost = _getTokenCost(candidate);
        int free = _getFreeSlots();
        if (cost > free)
        {
            TooExpensive = (candidate, cost, free);
            Version++;
            return false;
        }

        Version++;
        Wrong = null;
        if (_send != null)
        {
            Selected = null;
            Clicked?.Invoke(true);
            _send(new ChooseWord(Tokenizer.Id, wordIndex, candidate));
            return true;
        }

        IsPhrasePair = false;
        MarkedWord = candidate;
        StartSearch(new TokenPlace(wordIndex, 0));
        return true;
    }

    /// <summary>Gives the pair or the word up. Without all places it does not become a token.</summary>
    public void Cancel()
    {
        if (_send != null)
        {
            Selected = null;
            TooExpensive = null;
            Version++;
            if (Target != null)
            {
                _send(new CancelToken(Tokenizer.Id, Target));
            }

            return;
        }

        bool hadPair = Target != null;
        Pair = null;
        IsPhrasePair = false;
        MarkedWord = null;
        Selected = null;
        TooExpensive = null;
        Hits = 0;
        Combo = 0;
        Newest.Clear();
        Version++;
        if (hadPair)
        {
            Refresh();
        }
    }

    /// <param name="searchSpeed">Places per second that the computer finds by itself.</param>
    public void Step(double seconds, double searchSpeed)
    {
        _sinceHit += seconds;
        if (_sinceHit > ComboSeconds && Combo > 0)
        {
            Combo = 0;
            Version++;
        }

        if (Target == null)
        {
            _search = 0;
            UpdateText();
            return;
        }

        for (_search += seconds * searchSpeed; _search >= 1 && Target != null; _search--)
        {
            Newest.Clear();
            FindOne();
            Version++;
        }
    }

    public List<TokenPlace> FindPlaces()
    {
        var places = new List<TokenPlace>();
        if (Target == null)
        {
            return places;
        }

        if (IsPhrasePair && Pair is { } phrase)
        {
            for (int word = 0; word + 1 < Words.Count; word++)
            {
                if (IsPhraseMatchAt(word, phrase))
                {
                    places.Add(new TokenPlace(word, 0));
                    word++;
                }
            }

            return places;
        }

        for (int word = 0; word < Words.Count; word++)
        {
            for (int index = 0; index + 1 < Words[word].Count; index++)
            {
                var place = new TokenPlace(word, index);
                if (CountMatching(place) is > 0 and int count)
                {
                    places.Add(place);
                    index += count - 1;
                }
            }
        }

        return places;
    }

    /// <summary>
    /// How many tokens from this place on belong together: 2 for the searched pair, all tokens of the marked word, 0 if it is something else.
    /// </summary>
    public int CountMatching(TokenPlace place)
    {
        if (IsPhrasePair)
        {
            return Pair is { } phrase && place.Index == 0 && IsPhraseMatchAt(place.Word, phrase) ? 2 : 0;
        }

        List<string> word = Words[place.Word];
        if (Pair is { } pair)
        {
            return place.Index >= 0 && place.Index + 1 < word.Count && word[place.Index] == pair.First && word[place.Index + 1] == pair.Second ? 2 : 0;
        }

        // Capital letters make no difference for a word, as for all tokens. It can also be a part of a longer word.
        int letters = 0;
        for (int index = place.Index; MarkedWord != null && index >= 0 && index < word.Count; index++)
        {
            if (letters + word[index].Length > MarkedWord.Length
                || string.Compare(MarkedWord, letters, word[index], 0, word[index].Length, StringComparison.OrdinalIgnoreCase) != 0)
            {
                return 0;
            }

            letters += word[index].Length;
            if (letters == MarkedWord.Length)
            {
                // A single token is a place that was found already.
                int count = index - place.Index + 1;
                return count > 1 ? count : 0;
            }
        }

        return 0;
    }

    private bool IsPhraseMatchAt(int wordIndex, (string First, string Second) phrase) =>
        wordIndex >= 0 && wordIndex + 1 < Words.Count
        && Words[wordIndex].Count == 1 && Words[wordIndex + 1].Count == 1
        && Words[wordIndex][0].Equals(phrase.First, StringComparison.OrdinalIgnoreCase)
        && Words[wordIndex + 1][0].Equals(phrase.Second, StringComparison.OrdinalIgnoreCase);

    private bool CanStartPhraseFrom(TokenPlace place) =>
        (place.Word > 0 && CanMergeAcrossSpace(new TokenPlace(place.Word - 1, 0), place, out _, out _))
        || (place.Word + 1 < Words.Count && CanMergeAcrossSpace(place, new TokenPlace(place.Word + 1, 0), out _, out _));

    private bool CanMergeAcrossSpace(TokenPlace a, TokenPlace b, out int firstWord, out string combined)
    {
        firstWord = Math.Min(a.Word, b.Word);
        combined = "";
        TokenizerGen gen = _getGen();
        if (gen < TokenizerGen.Phrase || Math.Abs(a.Word - b.Word) != 1)
        {
            return false;
        }

        int secondWord = firstWord + 1;
        if (firstWord < 0 || secondWord >= Words.Count || Words[firstWord].Count != 1 || Words[secondWord].Count != 1)
        {
            return false;
        }

        combined = $"{Words[firstWord][0]} {Words[secondWord][0]}";
        return TokenIndex.CountWords(combined) <= TokenizerRules.GetMaxPhraseWords(gen)
            && combined.Length <= TokenizerRules.GetMaxPhraseChars(gen);
    }

    /// <summary>The start place of the searched match that was clicked, null if it is not one.</summary>
    private TokenPlace? FindStart(TokenPlace place)
    {
        if (IsPhrasePair && Pair is { } phrase)
        {
            if (IsPhraseMatchAt(place.Word, phrase))
            {
                return new TokenPlace(place.Word, 0);
            }

            if (place.Word > 0 && IsPhraseMatchAt(place.Word - 1, phrase))
            {
                return new TokenPlace(place.Word - 1, 0);
            }

            return null;
        }

        for (int index = place.Index; index >= 0; index--)
        {
            if (CountMatching(place with { Index = index }) > place.Index - index)
            {
                return place with { Index = index };
            }
        }

        return null;
    }

    private void ChooseWordPair(TokenPlace place)
    {
        List<string> word = Words[place.Word];
        string candidate = word[place.Index] + word[place.Index + 1];
        int cost = _getTokenCost(candidate);
        int free = _getFreeSlots();
        if (cost > free)
        {
            Selected = null;
            TooExpensive = (candidate, cost, free);
            Clicked?.Invoke(false);
            return;
        }

        if (!SendPair(place, word[place.Index], word[place.Index + 1], false))
        {
            StartPair(place, word[place.Index], word[place.Index + 1], false);
        }
    }

    private void ChoosePhrasePair(int firstWord)
    {
        string first = Words[firstWord][0];
        string second = Words[firstWord + 1][0];
        string candidate = $"{first} {second}";
        int cost = _getTokenCost(candidate);
        int free = _getFreeSlots();
        if (cost > free)
        {
            Selected = null;
            TooExpensive = (candidate, cost, free);
            Clicked?.Invoke(false);
            return;
        }

        if (!SendPair(new TokenPlace(firstWord, 0), first, second, true))
        {
            StartPair(new TokenPlace(firstWord, 0), first, second, true);
        }
    }

    private void StartPair(TokenPlace place, string first, string second, bool isPhrase)
    {
        IsPhrasePair = isPhrase;
        Pair = (first, second);
        StartSearch(place);
    }

    private void StartSearch(TokenPlace place)
    {
        Selected = null;
        Hits = 0;
        Combo = 0;
        LastCompleted = null;
        TooExpensive = null;
        Newest.Clear();
        ReportClick(true);
        Join(place);
    }

    private void Join(TokenPlace place)
    {
        Merge(place);
        int open = OpenPlaces;
        if ((double)Hits / (Hits + open) < SnapShare)
        {
            return;
        }

        while (FindPlaces() is { Count: > 0 } rest)
        {
            Merge(rest[0]);
        }

        string token = Target!;
        LastCompleted = (token, Hits);

        // A pair only joins its own places, but a whole word or phrase can also change surrounding splits.
        _isOutdated |= MarkedWord != null || IsPhrasePair;
        Pair = null;
        IsPhrasePair = false;
        MarkedWord = null;
        Combo = 0;
        if (!Tokenizer.Tokens.Any(existing => existing.Equals(token, StringComparison.OrdinalIgnoreCase)))
        {
            Tokenizer.Tokens.Add(token);
        }

        CompletedCount++;
        UpdateText();
        Completed?.Invoke(token);
    }

    private void Merge(TokenPlace place)
    {
        if (IsPhrasePair)
        {
            string combined = $"{Words[place.Word][0]} {Words[place.Word + 1][0]}";
            Words[place.Word][0] = combined;
            Words.RemoveAt(place.Word + 1);
            Newest.Add(new TokenPlace(place.Word, 0));
            Hits++;
            return;
        }

        List<string> word = Words[place.Word];
        int count = CountMatching(place);
        word[place.Index] = string.Concat(word.Skip(place.Index).Take(count));
        word.RemoveRange(place.Index + 1, count - 1);
        Newest.Add(place);
        Hits++;
    }

    private void FindOne()
    {
        List<TokenPlace> places = FindPlaces();
        if (places.Count > 0)
        {
            Join(places[_random.Next(places.Count)]);
        }
    }

    private void UpdateText()
    {
        if (_isOutdated && Target == null)
        {
            SplitAgain();
        }
    }

    /// <summary>If a token is selected and would change, its word stays as it is until the player has chosen something else.</summary>
    private void SplitAgain()
    {
        _isOutdated = false;
        string fullLine = string.Join(' ', Words.Select(word => string.Concat(word)));
        List<List<string>> rebuilt = TokenizerRules.SplitLineSegments(fullLine, Tokenizer.Tokens);
        if (rebuilt.Count != Words.Count)
        {
            if (Selected != null)
            {
                _isOutdated = true;
                return;
            }

            Words.Clear();
            Words.AddRange(rebuilt);
            Newest.Clear();
            Wrong = null;
            Version++;
            return;
        }

        bool hasChanged = false;
        for (int index = 0; index < Words.Count; index++)
        {
            if (rebuilt[index].SequenceEqual(Words[index]))
            {
                continue;
            }

            if (Selected?.Word == index)
            {
                _isOutdated = true;
                continue;
            }

            Words[index] = rebuilt[index];
            hasChanged = true;
        }

        if (hasChanged)
        {
            Newest.Clear();
            Wrong = null;
            Version++;
        }
    }
}
