using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Simulation.Language;

/// <summary>A tokenizer the player has trained: a list of letter groups that count as one token.</summary>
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
public readonly record struct TokenCandidate(string Token, double Saved);

/// <summary>Splits texts with the tokens of a tokenizer and measures how good they are.</summary>
public sealed partial class TokenizerRules(GameData data)
{
    private readonly ConditionalWeakTable<TokenIndex, ConcurrentDictionary<string, double>> _measured = [];
    private readonly ConcurrentDictionary<string, TextWords> _textWords = [];

    /// <summary>Capital letters make no difference. The longest known token wins, so a token can be deleted without breaking longer ones.</summary>
    public static List<string> Split(string word, IReadOnlyCollection<string> tokens) => Split(word, TokenIndex.Get(tokens));

    /// <summary>A whole answer as the tokens in which a model writes it. The space belongs to the token after it.</summary>
    public static List<string> SplitText(string text, IReadOnlyCollection<string> tokens)
    {
        TokenIndex index = TokenIndex.Get(tokens);
        var parts = new List<string>();
        foreach (string word in text.Split(' '))
        {
            List<string> split = Split(word, index);
            if (parts.Count > 0 && split.Count > 0)
            {
                split[0] = " " + split[0];
            }

            parts.AddRange(split);
        }

        return parts;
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
            TextWords texts = GetTextWords(group);
            int parts = texts.Words.Sum(entry => entry.Times * index.CountParts(entry.Word));
            return parts == 0 ? 1 : (double)texts.Letters / parts;
        });
    }

    /// <summary>The same for a mix of datasets. A tokenizer made for code helps little with cooking recipes.</summary>
    public double MeasureMix(IReadOnlyList<string> tokens, IReadOnlyDictionary<string, double> mix)
    {
        double total = mix.Values.Sum();
        return total <= 0 ? 1 : mix.Sum(entry => entry.Value / total * MeasureGroup(tokens, data.GetDataset(entry.Key).TextGroup));
    }

    /// <summary>10 tokens at the start, about twice as many for every tenfold of memory. The numbers are in the data.</summary>
    public int GetTokenLimit(double memory)
    {
        TokenBalance balance = data.Balance.Tokens;
        double limit = balance.StartLimit * Math.Pow(Math.Max(0, memory) / balance.StartMemory, balance.Exponent);
        return (int)Math.Floor(Math.Clamp(limit, balance.StartLimit, balance.MaxLimit) + 1e-9);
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
    private TextWords[] GetTextWords(IEnumerable<string> datasetIds) =>
        [.. datasetIds.Select(id => data.GetDataset(id).TextGroup).Distinct().Select(GetTextWords)];

    private TextWords GetTextWords(string group) => _textWords.GetOrAdd(group, _ =>
    {
        (string Word, int Times)[] words =
        [
            .. data.DatasetTexts.GetValueOrDefault(group, [])
                .SelectMany(text => text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .GroupBy(word => word, StringComparer.OrdinalIgnoreCase)
                .Select(same => (same.Key, same.Count())),
        ];
        return new TextWords(words, words.Sum(entry => entry.Word.Length * entry.Times));
    });

    /// <summary>The different words in the texts of a group and how often they occur.</summary>
    private sealed record TextWords((string Word, int Times)[] Words, int Letters);
}

public readonly record struct TokenPlace(int Word, int Index);

/// <summary>
/// The page on which the player searches for tokens: choose two neighbours, then find all other places where they occur.
/// When most of them are found, the pair becomes a token of the tokenizer. Big tokenizers can also search for whole words.
/// </summary>
public sealed class TokenPage
{
    private const int TextLetters = 250;
    private const double SnapShare = 0.8;
    private const double ComboSeconds = 2;
    private const int ComboGift = 4;

    private readonly GameData _data;
    private readonly Random _random;
    private double _sinceHit = 99;
    private double _search;

    /// <summary>A new token was found meanwhile, but the text is only split again when nothing can get lost.</summary>
    private bool _isOutdated;

    public TokenPage(GameData data, Tokenizer tokenizer, Random random)
    {
        _data = data;
        _random = random;
        Tokenizer = tokenizer;
        ShowNewText();
    }

    public Tokenizer Tokenizer { get; }

    /// <summary>Every word as its tokens.</summary>
    public List<List<string>> Words { get; } = [];

    public int LetterCount { get; private set; }

    public int TokenCount => Words.Sum(word => word.Count);

    /// <summary>The first letter of a new pair, the player still has to click its neighbour.</summary>
    public TokenPlace? Selected { get; private set; }

    public (string First, string Second)? Pair { get; private set; }

    /// <summary>The whole word the player searches for instead of a pair.</summary>
    public string? MarkedWord { get; private set; }

    /// <summary>What becomes a token when enough places are found, null while nothing is searched for.</summary>
    public string? Target => Pair is { } pair ? pair.First + pair.Second : MarkedWord;

    public int Hits { get; private set; }

    public int OpenPlaces => FindPlaces().Count;

    public int Combo { get; private set; }

    /// <summary>Changes with everything that changes the picture.</summary>
    public int Version { get; private set; }

    /// <summary>Joined by the last click or by the computer, for the animation.</summary>
    public List<TokenPlace> Newest { get; } = [];

    public TokenPlace? Wrong { get; private set; }

    /// <summary>The token that was completed last and how often it was found.</summary>
    public (string Token, int Count)? LastCompleted { get; private set; }

    public event Action<string>? Completed;

    public event Action<bool>? Clicked;

    public void ShowNewText()
    {
        Cancel();
        LastCompleted = null;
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

            foreach (string word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                Words.Add(TokenizerRules.Split(word, Tokenizer.Tokens));
                LetterCount += word.Length;
            }
        }

        _isOutdated = false;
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

    /// <param name="hasRoom">False if the tokenizer is full, then no new pair can be started.</param>
    public void Click(TokenPlace place, bool hasRoom)
    {
        Version++;
        Wrong = null;
        List<string> word = Words[place.Word];
        if (Target != null)
        {
            int index = FindStart(place);
            if (index < 0)
            {
                Combo = 0;
                Wrong = place;
                Clicked?.Invoke(false);
                return;
            }

            Combo = _sinceHit < ComboSeconds ? Combo + 1 : 1;
            _sinceHit = 0;
            Newest.Clear();
            Clicked?.Invoke(true);
            Join(place with { Index = index });
            if (Target != null && Combo % ComboGift == 0)
            {
                FindOne();
            }
        }
        else if (!hasRoom)
        {
            Selected = null;
        }
        else if (Selected is { } selected && selected.Word == place.Word && Math.Abs(selected.Index - place.Index) == 1)
        {
            Choose(place with { Index = Math.Min(place.Index, selected.Index) });
        }
        else
        {
            Selected = word.Count < 2 || Selected == place ? null : place;
        }
    }

    /// <summary>Marks a whole word in one go, then its other places are searched like those of a pair.</summary>
    /// <returns>False if the word is already one token, or if the player is still searching for something else.</returns>
    public bool ChooseWord(int wordIndex)
    {
        UpdateText();
        if (Target != null || Words[wordIndex].Count < 2)
        {
            return false;
        }

        Version++;
        Wrong = null;
        MarkedWord = string.Concat(Words[wordIndex]);
        StartSearch(new TokenPlace(wordIndex, 0));
        return true;
    }

    /// <summary>Gives the pair or the word up. Without all places it does not become a token.</summary>
    public void Cancel()
    {
        bool hadPair = Target != null;
        Pair = null;
        MarkedWord = null;
        Selected = null;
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
        for (int word = 0; Target != null && word < Words.Count; word++)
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

    /// <summary>The first token of the searched place that was clicked, -1 if it is not one.</summary>
    private int FindStart(TokenPlace place)
    {
        for (int index = place.Index; index >= 0; index--)
        {
            if (CountMatching(place with { Index = index }) > place.Index - index)
            {
                return index;
            }
        }

        return -1;
    }

    private void Choose(TokenPlace place)
    {
        List<string> word = Words[place.Word];
        Pair = (word[place.Index], word[place.Index + 1]);
        StartSearch(place);
    }

    private void StartSearch(TokenPlace place)
    {
        Selected = null;
        Hits = 0;
        Combo = 0;
        LastCompleted = null;
        Newest.Clear();
        Clicked?.Invoke(true);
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

        // A pair only joins its own places, but a whole word can also be split differently inside of longer words.
        _isOutdated |= MarkedWord != null;
        Pair = null;
        MarkedWord = null;
        Combo = 0;
        if (!Tokenizer.Tokens.Contains(token))
        {
            Tokenizer.Tokens.Add(token);
        }

        UpdateText();
        Completed?.Invoke(token);
    }

    private void Merge(TokenPlace place)
    {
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
        bool hasChanged = false;
        for (int index = 0; index < Words.Count; index++)
        {
            List<string> split = TokenizerRules.Split(string.Concat(Words[index]), Tokenizer.Tokens);
            if (split.SequenceEqual(Words[index]))
            {
                continue;
            }

            if (Selected?.Word == index)
            {
                _isOutdated = true;
                continue;
            }

            Words[index] = split;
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
