using System.Runtime.InteropServices;

namespace TrainYourAI.Simulation.Language;

/// <summary>What the texts of some datasets say about a list of tokens.</summary>
/// <param name="Candidates">Possible new tokens, the best one first.</param>
/// <param name="Shares">For every token the share of all letters it is used for, 0 to 1.</param>
/// <param name="Useless">Tokens that are never used, because longer ones always win.</param>
public sealed record TokenAnalysis(
    IReadOnlyList<TokenCandidate> Candidates, IReadOnlyDictionary<string, double> Shares, IReadOnlyList<string> Useless);

public sealed partial class TokenizerRules
{
    /// <summary>Whole words are easier to understand than parts of words, so they come first when both save about the same.</summary>
    private const double WordBonus = 1.5;

    /// <summary>
    /// The best new tokens for the texts of these datasets: whole words and parts that occur in several words, sorted by how many
    /// tokens they really save together with the known ones. Can run on another thread, but then it needs its own copy of the tokens.
    /// </summary>
    public List<TokenCandidate> FindCandidates(IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds, int count) =>
        FindCandidates(TokenIndex.Get(tokens), GetTextWords(datasetIds), count);

    /// <summary>For every token the share of all letters it is used for, 0 to 1. Tokens with 0 are useless.</summary>
    public Dictionary<string, double> MeasureShares(IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds) =>
        MeasureShares(TokenIndex.Get(tokens), GetTextWords(datasetIds));

    /// <summary>Everything at once, for the search of a model and the list of tokens.</summary>
    public TokenAnalysis Analyze(IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds, int count) =>
        Analyze(TokenIndex.Get(tokens), datasetIds, count);

    internal TokenAnalysis Analyze(TokenIndex index, IEnumerable<string> datasetIds, int count)
    {
        TextWords[] texts = GetTextWords(datasetIds);
        Dictionary<string, double> shares = MeasureShares(index, texts);
        return new TokenAnalysis(FindCandidates(index, texts, count), shares, [.. index.Tokens.Where(token => shares[token] <= 0).Distinct()]);
    }

    private static Dictionary<string, double> MeasureShares(TokenIndex index, TextWords[] texts)
    {
        var shares = new Dictionary<string, double>();
        foreach (string token in index.Tokens)
        {
            shares[token] = 0;
        }

        double letters = Math.Max(1, texts.Sum(text => text.Letters));
        foreach ((string word, int times) in texts.SelectMany(text => text.Words))
        {
            for (int position = 0; position < word.Length;)
            {
                int length = index.FindLength(word.AsSpan(position));
                if (length > 1 && index.TryGetToken(word.AsSpan(position, length), out string? token))
                {
                    shares[token!] += times * length / letters;
                }

                position += length;
            }
        }

        return shares;
    }

    private static List<TokenCandidate> FindCandidates(TokenIndex index, TextWords[] texts, int count)
    {
        var found = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
        var lookup = found.GetAlternateLookup<ReadOnlySpan<char>>();
        double all = 0;
        int[] lengths = [];
        int[] partsToEnd = [];
        foreach ((string word, int times) in texts.SelectMany(text => text.Words))
        {
            if (lengths.Length < word.Length)
            {
                lengths = new int[word.Length];
                partsToEnd = new int[word.Length + 1];
            }

            // A new token only changes something where the old split has a border. From there on it saves the parts it covers.
            partsToEnd[word.Length] = 0;
            for (int position = word.Length - 1; position >= 0; position--)
            {
                lengths[position] = index.FindLength(word.AsSpan(position));
                partsToEnd[position] = 1 + partsToEnd[position + lengths[position]];
            }

            all += times * partsToEnd[0];
            for (int start = 0; start < word.Length; start += lengths[start])
            {
                for (int length = lengths[start] + 1; start + length <= word.Length; length++)
                {
                    ReadOnlySpan<char> part = word.AsSpan(start, length);
                    if (IsUsedBefore(word, start, part, lengths))
                    {
                        continue;
                    }

                    int saved = partsToEnd[start] - 1 - CountPartsWith(word, start + length, part, lengths, partsToEnd);
                    ref Found entry = ref CollectionsMarshal.GetValueRefOrAddDefault(lookup, part, out _);
                    entry.Saved += times * saved;
                    entry.Words++;
                    entry.IsWord |= length == word.Length;
                }
            }
        }

        // A part that occurs in a single word is never better than the whole word.
        return
        [
            .. found.Where(entry => entry.Value.Saved > 0 && (entry.Value.IsWord || entry.Value.Words > 1))
                .OrderByDescending(entry => entry.Value.Saved * (entry.Value.IsWord ? WordBonus : 1))
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .Take(count)
                .Select(entry => new TokenCandidate(entry.Key, entry.Value.Saved / all)),
        ];
    }

    /// <summary>True if the same part was already possible at an earlier border of this word, then it was counted there.</summary>
    private static bool IsUsedBefore(string word, int start, ReadOnlySpan<char> part, int[] lengths)
    {
        for (int border = 0; border < start; border += lengths[border])
        {
            if (part.Length > lengths[border] && word.AsSpan(border, part.Length).Equals(part, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Number of parts from a position to the end of the word if the new token is known, too.</summary>
    private static int CountPartsWith(string word, int position, ReadOnlySpan<char> token, int[] lengths, int[] partsToEnd)
    {
        if (word.AsSpan(position).IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0)
        {
            return partsToEnd[position];
        }

        int parts = 0;
        for (; position < word.Length; parts++)
        {
            bool isToken = token.Length > lengths[position] && word.AsSpan(position).StartsWith(token, StringComparison.OrdinalIgnoreCase);
            position += isToken ? token.Length : lengths[position];
        }

        return parts;
    }

    private struct Found
    {
        public int Saved;
        public int Words;
        public bool IsWord;
    }
}
