using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Simulation.Language;

/// <summary>What all players see of a page. The first token of a new pair is not part of it, everybody chooses that alone.</summary>
internal sealed class TokenPageData
{
    public List<List<string>> Words { get; set; } = [];

    public string? First { get; set; }

    public string? Second { get; set; }

    public bool IsPhrase { get; set; }

    public string? MarkedWord { get; set; }

    public int Hits { get; set; }

    public int Combo { get; set; }

    public List<TokenPlace> Newest { get; set; } = [];

    public string? LastToken { get; set; }

    public int LastCount { get; set; }

    public int CompletedCount { get; set; }

    public int TextNumber { get; set; }

    public int LetterCount { get; set; }
}

/// <summary>Several players with the same page. The host has the real one, guests have a copy of it.</summary>
public sealed partial class TokenPage
{
    /// <summary>Only for a copy: brings a command to the host.</summary>
    private readonly Action<GameCommand>? _send;

    private bool _isForGuest;

    /// <summary>True for a copy that has not got its text yet.</summary>
    internal bool IsWaiting { get; private set; }

    /// <summary>Goes up with every new text.</summary>
    internal int TextNumber { get; private set; }

    private int CompletedCount { get; set; }

    internal static TokenPage CreateCopy(
        GameData data,
        Tokenizer tokenizer,
        Random random,
        Func<TokenizerGen> getGen,
        Func<string, int> getTokenCost,
        Func<int> getFreeSlots,
        Action<GameCommand> send) => new(data, tokenizer, random, getGen, getTokenCost, getFreeSlots, send) { IsWaiting = true };

    internal TokenPageData GetData() => new()
    {
        Words = Words,
        First = Pair?.First,
        Second = Pair?.Second,
        IsPhrase = IsPhrasePair,
        MarkedWord = MarkedWord,
        Hits = Hits,
        Combo = Combo,
        Newest = Newest,
        LastToken = LastCompleted?.Token,
        LastCount = LastCompleted?.Count ?? 0,
        CompletedCount = CompletedCount,
        TextNumber = TextNumber,
        LetterCount = LetterCount,
    };

    internal void Apply(TokenPageData data)
    {
        // What this player has selected stays, as long as its word is still the same.
        if (Selected is { } selected
            && (data.TextNumber != TextNumber || selected.Word >= data.Words.Count || !data.Words[selected.Word].SequenceEqual(Words[selected.Word])))
        {
            Selected = null;
        }

        bool isCompleted = !IsWaiting && data.TextNumber == TextNumber && data.CompletedCount > CompletedCount;
        Words.Clear();
        Words.AddRange(data.Words);
        Newest.Clear();
        Newest.AddRange(data.Newest);
        Pair = data is { First: { } first, Second: { } second } ? (first, second) : null;
        IsPhrasePair = data.IsPhrase;
        MarkedWord = data.MarkedWord;
        Hits = data.Hits;
        Combo = data.Combo;
        LastCompleted = data.LastToken != null ? (data.LastToken, data.LastCount) : null;
        CompletedCount = data.CompletedCount;
        TextNumber = data.TextNumber;
        LetterCount = data.LetterCount;
        Wrong = null;
        IsWaiting = false;
        if (Target != null)
        {
            Selected = null;
            TooExpensive = null;
        }

        Version++;
        if (isCompleted && LastCompleted is { } completed)
        {
            Completed?.Invoke(completed.Token);
        }
    }

    /// <summary>A guest has clicked while a pair or a word is searched for.</summary>
    /// <returns>False if it came too late, because the place was joined meanwhile or something else is searched for.</returns>
    internal bool ClickForGuest(TokenPlace place, string target, bool isHit)
    {
        if (Target != target || !IsInText(place))
        {
            return false;
        }

        if (!isHit)
        {
            Combo = 0;
            Version++;
            return true;
        }

        if (FindStart(place) is not { } hit)
        {
            return false;
        }

        Version++;
        Wrong = null;
        CountCombo();
        JoinWithGift(hit);
        return true;
    }

    internal bool ChoosePairForGuest(TokenPlace place, string first, string second, bool isPhrase)
    {
        if (Target != null || !IsInText(place))
        {
            return false;
        }

        List<string> word = Words[place.Word];
        bool isThere = isPhrase
            ? place.Index == 0 && word[0] == first && CanMergeAcrossSpace(place, new TokenPlace(place.Word + 1, 0), out _, out _)
                && Words[place.Word + 1][0] == second
            : place.Index + 1 < word.Count && word[place.Index] == first && word[place.Index + 1] == second;
        if (!isThere || _getTokenCost(isPhrase ? $"{first} {second}" : first + second) > _getFreeSlots())
        {
            return false;
        }

        Version++;
        Wrong = null;
        ActForGuest(() => StartPair(place, first, second, isPhrase));
        return true;
    }

    internal bool ChooseWordForGuest(int index, string word)
    {
        UpdateText();
        if (Target != null || index < 0 || index >= Words.Count || Words[index].Count < 2 || string.Concat(Words[index]) != word
            || _getTokenCost(word) > _getFreeSlots())
        {
            return false;
        }

        return ActForGuest(() => ChooseWord(index));
    }

    private bool IsInText(TokenPlace place) =>
        place.Word >= 0 && place.Word < Words.Count && place.Index >= 0 && place.Index < Words[place.Word].Count;

    /// <summary>For a copy: hands the pair to the host.</summary>
    private bool SendPair(TokenPlace place, string first, string second, bool isPhrase)
    {
        if (_send == null)
        {
            return false;
        }

        Selected = null;
        Clicked?.Invoke(true);
        _send(new ChoosePair(Tokenizer.Id, place, first, second, isPhrase));
        return true;
    }

    /// <summary>The click of somebody else makes no sound here.</summary>
    private void ReportClick(bool isHit)
    {
        if (!_isForGuest)
        {
            Clicked?.Invoke(isHit);
        }
    }

    private void ActForGuest(Action action) => ActForGuest(() =>
    {
        action();
        return true;
    });

    private bool ActForGuest(Func<bool> action)
    {
        _isForGuest = true;
        try
        {
            return action();
        }
        finally
        {
            _isForGuest = false;
        }
    }
}
