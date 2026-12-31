using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TrainYourAI.Simulation.Language;

/// <summary>A list of tokens, prepared so that the longest one that fits is found quickly. Never changes, so several threads can use it.</summary>
internal sealed class TokenIndex
{
    private static readonly TokenIndex Empty = new([]);
    private static readonly ConditionalWeakTable<object, TokenIndex> Known = [];

    private readonly string[] _tokens;
    private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> _lookup;
    private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> _phraseLookup;

    /// <summary>The lengths of the word tokens that can start with an ASCII letter, longest first.</summary>
    private readonly int[]?[] _lengths = new int[128][];

    /// <summary>For all other first letters: the lengths of all word tokens.</summary>
    private readonly int[] _allLengths;

    private TokenIndex(string[] tokens)
    {
        _tokens = tokens;
        string[] wordTokens = [.. tokens.Where(token => token.Length > 1 && !token.Contains(' '))];
        string[] phraseTokens = [.. tokens.Where(token => token.Length > 2 && token.Contains(' '))];
        _lookup = new HashSet<string>(wordTokens, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
        _phraseLookup = new HashSet<string>(phraseTokens, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
        MaxPhraseWords = phraseTokens.Length == 0 ? 1 : phraseTokens.Max(CountWords);
        _allLengths = SortLengths(wordTokens);

        // Some rare letters are the same as an ASCII letter without capitals, so their tokens count for every first letter.
        string[] special = [.. wordTokens.Where(token => !char.IsAscii(token[0]))];
        var byLetter = new HashSet<int>?[_lengths.Length];
        foreach (string token in wordTokens)
        {
            if (char.IsAscii(token[0]))
            {
                (byLetter[char.ToUpperInvariant(token[0])] ??= []).Add(token.Length);
            }
        }

        int[]? specialLengths = special.Length > 0 ? SortLengths(special) : null;
        for (int letter = 0; letter < _lengths.Length; letter++)
        {
            HashSet<int>? own = byLetter[char.ToUpperInvariant((char)letter)];
            _lengths[letter] = own == null ? specialLengths : [.. own.Union(specialLengths ?? []).OrderDescending()];
        }
    }

    public IReadOnlyList<string> Tokens => _tokens;

    public bool HasPhrases => MaxPhraseWords > 1;

    public int MaxPhraseWords { get; }

    /// <summary>
    /// The index of a list. Lists can change at any time, so the tokens are compared with the ones the index was made for.
    /// That takes a few microseconds even for thousands of tokens.
    /// </summary>
    public static TokenIndex Get(IReadOnlyCollection<string> tokens)
    {
        if (tokens.Count == 0)
        {
            return Empty;
        }

        if (Known.TryGetValue(tokens, out TokenIndex? known) && known.IsFor(tokens))
        {
            return known;
        }

        var index = new TokenIndex([.. tokens]);
        Known.AddOrUpdate(tokens, index);
        return index;
    }

    /// <summary>Length of the longest word token that starts at the first letter, 1 if there is none.</summary>
    public int FindLength(ReadOnlySpan<char> text)
    {
        int[]? lengths = text[0] < _lengths.Length ? _lengths[text[0]] : _allLengths;
        if (lengths != null)
        {
            foreach (int length in lengths)
            {
                if (length <= text.Length && _lookup.Contains(text[..length]))
                {
                    return length;
                }
            }
        }

        return 1;
    }

    /// <summary>The word token in the way it is written in the list.</summary>
    public bool TryGetToken(ReadOnlySpan<char> text, out string? token) => _lookup.TryGetValue(text, out token);

    /// <summary>The multi-word phrase token in the way it is written in the list.</summary>
    public bool TryGetPhrase(ReadOnlySpan<char> text, out string? token) => _phraseLookup.TryGetValue(text, out token);

    public bool ContainsPhrase(ReadOnlySpan<char> text) => _phraseLookup.Contains(text);

    public int CountParts(ReadOnlySpan<char> word)
    {
        int count = 0;
        for (int position = 0; position < word.Length; count++)
        {
            position += FindLength(word[position..]);
        }

        return count;
    }

    public static int CountWords(string token)
    {
        int words = 1;
        for (int index = 0; index < token.Length; index++)
        {
            if (token[index] == ' ')
            {
                words++;
            }
        }

        return words;
    }

    private static int[] SortLengths(IEnumerable<string> tokens) => [.. tokens.Select(token => token.Length).Distinct().OrderDescending()];

    private bool IsFor(IReadOnlyCollection<string> tokens)
    {
        if (tokens.Count != _tokens.Length)
        {
            return false;
        }

        if (tokens is List<string> list)
        {
            return CollectionsMarshal.AsSpan(list).SequenceEqual(_tokens);
        }

        int index = 0;
        foreach (string token in tokens)
        {
            if (token != _tokens[index++])
            {
                return false;
            }
        }

        return true;
    }
}
