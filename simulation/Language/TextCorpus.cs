using System.Collections.Concurrent;

namespace TrainYourAI.Simulation.Language;

/// <summary>One line of a text with the places of its words, so that words and phrases can be compared without new strings.</summary>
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
