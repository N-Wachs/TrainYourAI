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
    /// <summary>Whole words and phrases are easier to understand than fragments, so they come first when saving about the same.</summary>
    private const double WordBonus = 1.5;

    /// <summary>
    /// The best new tokens for the texts of these datasets: whole words, subwords, and (in Gen 2 / Gen 3) multi-word phrases,
    /// sorted by how many tokens they save together with the known ones.
    /// </summary>
    public List<TokenCandidate> FindCandidates(
        IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds, int count, TokenizerGen gen = TokenizerGen.Subword) =>
        FindCandidates(TokenIndex.Get(tokens), GetCorpora(datasetIds), count, gen);

    /// <summary>For every token the share of all letters it is used for, 0 to 1. Tokens with 0 are useless.</summary>
    public Dictionary<string, double> MeasureShares(IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds) =>
        MeasureShares(TokenIndex.Get(tokens), GetCorpora(datasetIds));

    /// <summary>Everything at once, for the search of a model and the list of tokens.</summary>
    public TokenAnalysis Analyze(
        IReadOnlyCollection<string> tokens, IEnumerable<string> datasetIds, int count, TokenizerGen gen = TokenizerGen.Subword) =>
        Analyze(TokenIndex.Get(tokens), datasetIds, count, gen);

    internal TokenAnalysis Analyze(
        TokenIndex index, IEnumerable<string> datasetIds, int count, TokenizerGen gen = TokenizerGen.Subword)
    {
        TextCorpus[] corpora = GetCorpora(datasetIds);
        Dictionary<string, double> shares = MeasureShares(index, corpora);
        return new TokenAnalysis(FindCandidates(index, corpora, count, gen), shares, [.. index.Tokens.Where(token => shares[token] <= 0).Distinct()]);
    }

    private static Dictionary<string, double> MeasureShares(TokenIndex index, TextCorpus[] corpora)
    {
        var shares = new Dictionary<string, double>();
        foreach (string token in index.Tokens)
        {
            shares[token] = 0;
        }

        double letters = Math.Max(1, corpora.Sum(corpus => corpus.Letters));
        if (!index.HasPhrases)
        {
            foreach ((string word, int times) in corpora.SelectMany(corpus => corpus.Words))
            {
                AddWordShares(index, word, times, letters, shares);
            }

            return shares;
        }

        var unphrasedWords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (TextLine line in corpora.SelectMany(corpus => corpus.Lines))
        {
            for (int wordIndex = 0; wordIndex < line.WordCount;)
            {
                int matched = FindPhraseWordCount(line, wordIndex, index);
                if (matched > 1)
                {
                    ReadOnlySpan<char> phraseSpan = line.GetPhraseSpan(wordIndex, matched);
                    if (index.TryGetPhrase(phraseSpan, out string? phraseToken))
                    {
                        int phraseLetters = phraseSpan.Length - (matched - 1);
                        shares[phraseToken!] += phraseLetters / letters;
                    }

                    wordIndex += matched;
                }
                else
                {
                    string word = line.Words[wordIndex];
                    unphrasedWords[word] = unphrasedWords.GetValueOrDefault(word) + 1;
                    wordIndex++;
                }
            }
        }

        foreach ((string word, int times) in unphrasedWords)
        {
            AddWordShares(index, word, times, letters, shares);
        }

        return shares;
    }

    private static void AddWordShares(TokenIndex index, string word, int times, double totalLetters, Dictionary<string, double> shares)
    {
        for (int position = 0; position < word.Length;)
        {
            int length = index.FindLength(word.AsSpan(position));
            if (length > 1 && index.TryGetToken(word.AsSpan(position, length), out string? token))
            {
                shares[token!] += times * length / totalLetters;
            }

            position += length;
        }
    }

    private List<TokenCandidate> FindCandidates(TokenIndex index, TextCorpus[] corpora, int count, TokenizerGen gen)
    {
        var found = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
        var lookup = found.GetAlternateLookup<ReadOnlySpan<char>>();
        double allParts = 0;

        // 1. Word and subword candidates (from words not already absorbed into phrase tokens).
        IEnumerable<(string Word, int Times)> wordSource;
        if (!index.HasPhrases)
        {
            if (corpora.Length == 1)
            {
                wordSource = corpora[0].Words;
            }
            else
            {
                var merged = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (TextCorpus corpus in corpora)
                {
                    foreach ((string word, int times) in corpus.Words)
                    {
                        ref int slot = ref CollectionsMarshal.GetValueRefOrAddDefault(merged, word, out _);
                        slot += times;
                    }
                }

                wordSource = merged.Select(entry => (entry.Key, entry.Value));
            }
        }
        else
        {
            var unphrased = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (TextLine line in corpora.SelectMany(corpus => corpus.Lines))
            {
                for (int wordIndex = 0; wordIndex < line.WordCount;)
                {
                    int matched = FindPhraseWordCount(line, wordIndex, index);
                    if (matched > 1)
                    {
                        allParts++;
                        wordIndex += matched;
                    }
                    else
                    {
                        string word = line.Words[wordIndex];
                        unphrased[word] = unphrased.GetValueOrDefault(word) + 1;
                        wordIndex++;
                    }
                }
            }

            wordSource = unphrased.Select(entry => (entry.Key, entry.Value));
        }

        int[] lengths = [];
        int[] partsToEnd = [];
        foreach ((string word, int times) in wordSource)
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

            allParts += times * partsToEnd[0];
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

        // 2. Cross-space phrase candidates (Gen 2: up to 2 words, Gen 3: up to 4 words).
        int maxPhraseWords = GetMaxPhraseWords(gen);
        int maxPhraseChars = GetMaxPhraseChars(gen);
        if (maxPhraseWords >= 2)
        {
            CollectPhraseCandidates(index, corpora, maxPhraseWords, maxPhraseChars, found);
        }

        if (allParts <= 0)
        {
            return [];
        }

        // A subword part that occurs in a single word is never better than the whole word.
        // A phrase must occur at least twice across the corpus.
        return
        [
            .. found.Where(entry => entry.Value.Saved > 0 && (entry.Value.IsPhrase ? entry.Value.Words >= 2 : entry.Value.IsWord || entry.Value.Words > 1))
                .OrderByDescending(entry => entry.Value.Saved * (entry.Value.IsWord || entry.Value.IsPhrase ? WordBonus : 1))
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .Take(count)
                .Select(entry => new TokenCandidate(entry.Key, entry.Value.Saved / allParts, GetTokenCost(entry.Key, corpora))),
        ];
    }

    private static void CollectPhraseCandidates(
        TokenIndex index, TextCorpus[] corpora, int maxPhraseWords, int maxPhraseChars, Dictionary<string, Found> found)
    {
        var wordPartCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var lookup = found.GetAlternateLookup<ReadOnlySpan<char>>();
        var segments = new List<(int StartWord, int WordCount, int Parts)>(24);
        foreach (TextLine line in corpora.SelectMany(corpus => corpus.Lines))
        {
            if (line.WordCount < 2)
            {
                continue;
            }

            segments.Clear();
            for (int wordIndex = 0; wordIndex < line.WordCount;)
            {
                int matched = index.HasPhrases ? FindPhraseWordCount(line, wordIndex, index) : 1;
                if (matched > 1)
                {
                    segments.Add((wordIndex, matched, 1));
                    wordIndex += matched;
                }
                else
                {
                    string word = line.Words[wordIndex];
                    if (!wordPartCache.TryGetValue(word, out int parts))
                    {
                        parts = index.CountParts(word);
                        wordPartCache[word] = parts;
                    }

                    segments.Add((wordIndex, 1, parts));
                    wordIndex++;
                }
            }

            for (int startSeg = 0; startSeg < segments.Count; startSeg++)
            {
                int startWord = segments[startSeg].StartWord;
                int wordsCovered = segments[startSeg].WordCount;
                int partsCovered = segments[startSeg].Parts;
                for (int endSeg = startSeg + 1; endSeg < segments.Count; endSeg++)
                {
                    wordsCovered += segments[endSeg].WordCount;
                    if (wordsCovered > maxPhraseWords)
                    {
                        break;
                    }

                    partsCovered += segments[endSeg].Parts;
                    ReadOnlySpan<char> phraseSpan = line.GetPhraseSpan(startWord, wordsCovered);
                    if (phraseSpan.Length > maxPhraseChars)
                    {
                        break;
                    }

                    int saved = partsCovered - 1;
                    if (saved <= 0 || index.ContainsPhrase(phraseSpan))
                    {
                        continue;
                    }

                    ref Found entry = ref CollectionsMarshal.GetValueRefOrAddDefault(lookup, phraseSpan, out _);
                    entry.Saved += saved;
                    entry.Words++;
                    entry.IsPhrase = true;
                }
            }
        }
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
        public bool IsPhrase;
    }
}
