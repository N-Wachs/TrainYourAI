using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Simulation.Language;

public readonly record struct TokenPlace(int Word, int Index);

/// <summary>
/// The page on which the player searches for tokens: choose two neighbours, then find all other places where they occur.
/// When most of them are found, the pair becomes a token of the tokenizer. Big tokenizers can also search for whole words
/// and multi-word phrases across spaces (Gen 2 / Gen 3).
/// </summary>
public sealed partial class TokenPage
{
    /// <summary>When so many of all places are found, the rest joins by itself and the pair becomes a token.</summary>
    public const double SnapShare = 0.8;

    private const int TextLetters = 250;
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
        if (IsTooExpensive(candidate))
        {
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
        if (IsTooExpensive(candidate))
        {
            Selected = null;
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
        if (IsTooExpensive(candidate))
        {
            Selected = null;
            Clicked?.Invoke(false);
            return;
        }

        if (!SendPair(new TokenPlace(firstWord, 0), first, second, true))
        {
            StartPair(new TokenPlace(firstWord, 0), first, second, true);
        }
    }

    /// <summary>Also remembers it in <see cref="TooExpensive"/>, so the player learns why nothing happens.</summary>
    private bool IsTooExpensive(string candidate)
    {
        int cost = _getTokenCost(candidate);
        int free = _getFreeSlots();
        if (cost <= free)
        {
            return false;
        }

        TooExpensive = (candidate, cost, free);
        return true;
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
