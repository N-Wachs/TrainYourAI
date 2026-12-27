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
public sealed class TokenizerRules(GameData data)
{
    private readonly Dictionary<(string Tokens, string Group), double> _measured = [];

    /// <summary>Capital letters make no difference. The longest known token wins, so a token can be deleted without breaking longer ones.</summary>
    public static List<string> Split(string word, IReadOnlyCollection<string> tokens)
    {
        var parts = new List<string>();
        for (int position = 0; position < word.Length;)
        {
            string best = word.Substring(position, 1);
            foreach (string token in tokens)
            {
                if (token.Length > best.Length && string.Compare(word, position, token, 0, token.Length, StringComparison.OrdinalIgnoreCase) == 0
                    && position + token.Length <= word.Length)
                {
                    best = word.Substring(position, token.Length);
                }
            }

            parts.Add(best);
            position += best.Length;
        }

        return parts;
    }

    /// <summary>A whole answer as the tokens in which a model writes it. The space belongs to the token after it.</summary>
    public static List<string> SplitText(string text, IReadOnlyCollection<string> tokens)
    {
        var parts = new List<string>();
        foreach (string word in text.Split(' '))
        {
            List<string> split = Split(word, tokens);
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
        if (tokens.Count == 0 || !data.DatasetTexts.TryGetValue(group, out List<string>? texts))
        {
            return 1;
        }

        var key = (string.Join('\n', tokens), group);
        if (_measured.TryGetValue(key, out double known))
        {
            return known;
        }

        int letters = 0;
        int parts = 0;
        foreach (string word in texts.SelectMany(text => text.Split(' ')))
        {
            letters += word.Length;
            parts += Split(word, tokens).Count;
        }

        if (_measured.Count > 500)
        {
            _measured.Clear();
        }

        return _measured[key] = (double)letters / parts;
    }

    /// <summary>The same for a mix of datasets. A tokenizer made for code helps little with cooking recipes.</summary>
    public double MeasureMix(IReadOnlyList<string> tokens, IReadOnlyDictionary<string, double> mix)
    {
        double total = mix.Values.Sum();
        return total <= 0 ? 1 : mix.Sum(entry => entry.Value / total * MeasureGroup(tokens, data.GetDataset(entry.Key).TextGroup));
    }

    /// <summary>10 tokens at the start, about 10 more for every tenfold of memory.</summary>
    public static int GetTokenLimit(double memory) => 10 + (int)Math.Floor(10 * Math.Log10(Math.Max(1, memory / 20_000)) + 1e-9);
}

public readonly record struct TokenPlace(int Word, int Index);

/// <summary>
/// The page on which the player searches for tokens: choose two neighbours, then find all other places where they occur.
/// When most of them are found, the pair becomes a token of the tokenizer.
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

        Version++;
    }

    /// <summary>Splits the text again, needed after a token was deleted.</summary>
    public void Refresh()
    {
        Cancel();
        for (int index = 0; index < Words.Count; index++)
        {
            Words[index] = TokenizerRules.Split(string.Concat(Words[index]), Tokenizer.Tokens);
        }

        Version++;
    }

    /// <param name="hasRoom">False if the tokenizer is full, then no new pair can be started.</param>
    public void Click(TokenPlace place, bool hasRoom)
    {
        Version++;
        Wrong = null;
        List<string> word = Words[place.Word];
        if (Pair != null)
        {
            int index = IsPlace(place) ? place.Index : IsPlace(place with { Index = place.Index - 1 }) ? place.Index - 1 : -1;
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
            if (Pair != null && Combo % ComboGift == 0)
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

    /// <summary>Gives the pair up. Without all places it does not become a token.</summary>
    public void Cancel()
    {
        bool hadPair = Pair != null;
        Pair = null;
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

        if (Pair == null)
        {
            _search = 0;
            return;
        }

        for (_search += seconds * searchSpeed; _search >= 1 && Pair != null; _search--)
        {
            Newest.Clear();
            FindOne();
            Version++;
        }
    }

    public List<TokenPlace> FindPlaces()
    {
        var places = new List<TokenPlace>();
        for (int word = 0; Pair != null && word < Words.Count; word++)
        {
            for (int index = 0; index + 1 < Words[word].Count; index++)
            {
                if (IsPlace(new TokenPlace(word, index)))
                {
                    places.Add(new TokenPlace(word, index));
                    index++;
                }
            }
        }

        return places;
    }

    private bool IsPlace(TokenPlace place)
    {
        List<string> word = Words[place.Word];
        return Pair is { } pair && place.Index >= 0 && place.Index + 1 < word.Count
            && word[place.Index] == pair.First && word[place.Index + 1] == pair.Second;
    }

    private void Choose(TokenPlace place)
    {
        List<string> word = Words[place.Word];
        Pair = (word[place.Index], word[place.Index + 1]);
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

        string token = Pair!.Value.First + Pair.Value.Second;
        LastCompleted = (token, Hits);
        Pair = null;
        Combo = 0;
        if (!Tokenizer.Tokens.Contains(token))
        {
            Tokenizer.Tokens.Add(token);
        }

        Completed?.Invoke(token);
    }

    private void Merge(TokenPlace place)
    {
        List<string> word = Words[place.Word];
        word[place.Index] += word[place.Index + 1];
        word.RemoveAt(place.Index + 1);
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
}
