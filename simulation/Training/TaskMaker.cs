using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Simulation.Training;

/// <summary>Makes the prompts and the answers the player has to rate.</summary>
public sealed class TaskMaker(GameData data, Speech speech, Random random)
{
    private static readonly string[] SimplePrompts =
    [
        "Say something.", "Introduce yourself.", "What did you do today?", "Tell me about the weather.", "Say hello.",
        "What do you see?", "Tell me a story.", "What do you like?", "Describe a house.", "Write one sentence.",
        "What is in the fridge?", "Tell me about your day.", "Describe a cat.", "What comes to your mind?",
        "Write something about the garage.", "What do you dream of?", "Describe your friend.", "Say anything.",
    ];

    /// <summary>A real AI does not answer with one short sentence.</summary>
    private const int TextSentences = 4;

    /// <summary>From so many possible tasks the one is taken that gives nothing away by its tokens or its length.</summary>
    private const int TaskChoices = 4;

    /// <summary>Written tasks are not repeated before so many others were shown.</summary>
    private const int RecentPrompts = 12;

    private const int WordChoices = 8;
    private const int TextChoices = 5;
    private const int MistakeChoices = 9;
    private const int MediumMistakes = 3;
    private const int BadMistakes = 9;

    private readonly Queue<string> _recent = new();
    private readonly Dictionary<string, AnswerBalance> _balances = [];
    private readonly Dictionary<string, double[][][]> _measuredItems = [];
    private readonly HashSet<string> _realWords = FindRealWords(data);
    private readonly HashSet<string> _realParts = [];
    private string[] _tokens = [];
    private string[] _knownTokens = [];
    private TokenCounter _counter = new([]);

    /// <summary>Three tasks with different prompts, the player chooses which prompt to send.</summary>
    public List<RatingTask> CreateSuggestions(string focusId, double stage, IReadOnlyDictionary<string, double> mix, IReadOnlyList<string>? tokens = null)
    {
        SetTokens(tokens ?? []);
        var tasks = new List<RatingTask>();
        for (int attempt = 0; attempt < 60 && tasks.Count < 3; attempt++)
        {
            RatingTask task = Create(focusId, stage, mix);
            if (tasks.All(other => other.Prompt != task.Prompt))
            {
                tasks.Add(task);
                _recent.Enqueue(task.Prompt);
            }
        }

        while (_recent.Count > RecentPrompts)
        {
            _recent.Dequeue();
        }

        return tasks;
    }

    private RatingTask Create(string focusId, double stage, IReadOnlyDictionary<string, double> mix)
    {
        double dice = random.NextDouble();
        if (focusId == "spelling" && dice < 0.35)
        {
            return CreateMistakeSearch();
        }

        if (!_balances.TryGetValue(focusId, out AnswerBalance? balance))
        {
            _balances[focusId] = balance = new AnswerBalance();
        }

        TaskType type = dice < 0.55 ? TaskType.PickBest : dice < 0.78 ? TaskType.SortAnswers : TaskType.GoodOrBad;
        ((string prompt, string good, string medium, string bad), bool isGood) = ChooseTexts(focusId, stage, balance, type == TaskType.GoodOrBad);
        List<Answer> answers = [new(good, 2), new(medium, 1), new(bad, 0)];
        if (focusId is not ("letters" or "syllables" or "lengths" or "syntax" or "translation" or "maths"))
        {
            answers = answers.ConvertAll(answer => answer with { Text = AddTone(answer.Text, mix) });
        }

        Answer[] shuffled = [.. answers];
        random.Shuffle(shuffled);
        return new RatingTask
        {
            Type = type,
            Prompt = prompt,
            // Good or bad is only asked for clear cases.
            Answers = type == TaskType.GoodOrBad ? [isGood ? answers[0] : answers[2]] : [.. shuffled],
        };
    }

    private void SetTokens(IReadOnlyList<string> tokens)
    {
        if (_realParts.Count == 0)
        {
            _realParts.UnionWith(_realWords.SelectMany(GetParts));
        }

        if (tokens.SequenceEqual(_tokens))
        {
            return;
        }

        _tokens = [.. tokens];
        // A model that knows nothing yet says random tokens of its tokenizer.
        _knownTokens = [.. _tokens.Where(token => token.Length > 1 && token.All(char.IsAsciiLetterLower))];
        _counter = new TokenCounter(_tokens);
        _balances.Clear();
        _measuredItems.Clear();
    }

    /// <summary>Out of several possible tasks the one in which tokens and lengths help the least.</summary>
    /// <param name="isSingle">Only the good or the bad answer is shown, IsGood says which one.</param>
    private ((string Prompt, string Good, string Medium, string Bad) Texts, bool IsGood) ChooseTexts(
        string focusId, double stage, AnswerBalance balance, bool isSingle)
    {
        var choices = new List<((string Prompt, string Good, string Medium, string Bad) Texts, double[][] Visible)>();
        IReadOnlyList<double[][]>? all = null;
        if (data.RatingItems.TryGetValue(focusId, out List<RatingItem>? items) && items.Count > 0)
        {
            if (!_measuredItems.TryGetValue(focusId, out double[][][]? measured))
            {
                _measuredItems[focusId] = measured = [.. items.Select(item => Measure(item.Good, item.Medium, item.Bad))];
            }

            all = measured;
            int[] numbers = [.. Enumerable.Range(0, items.Count)];
            random.Shuffle(numbers);
            choices.AddRange(numbers.OrderBy(number => _recent.Contains(items[number].Prompt)).Take(Math.Max(1, items.Count - RecentPrompts))
                .Select(number => ((items[number].Prompt, items[number].Good, items[number].Medium, items[number].Bad), measured[number])));
        }
        else
        {
            // Changing words takes longer than putting tokens together.
            int count = focusId == "spelling" ? TaskChoices - 1 : TaskChoices;
            for (int number = 0; number < count * 3 && choices.Count < count; number++)
            {
                (string Prompt, string Good, string Medium, string Bad) texts = CreateTexts(focusId, stage);
                if (texts.Good != texts.Medium && texts.Good != texts.Bad && texts.Medium != texts.Bad)
                {
                    choices.Add((texts, Measure(texts.Good, texts.Medium, texts.Bad)));
                }
            }
        }

        if (isSingle)
        {
            double[][][] visibleOnes = [.. choices.Select(choice => choice.Visible)];
            (int number, bool isGood) = balance.ChooseSingle(visibleOnes, all ?? visibleOnes, random);
            return (choices[number].Texts, isGood);
        }

        ((string, string, string, string) chosen, double[][] visible) = choices.MinBy(choice => balance.GetPenalty(choice.Visible));
        balance.Add(visible);
        return (chosen, true);
    }

    private double[][] Measure(params string[] answers) => [.. answers.Select(_counter.Measure)];

    private (string Prompt, string Good, string Medium, string Bad) CreateTexts(string focusId, double stage)
    {
        string prompt = PickPrompt();
        switch (focusId)
        {
            case "letters":
                return Compose(prompt, true, _ => NoiseWord(0), index => NoiseWord(index % 6 == 3 ? 1 : 0), _ => NoiseWord(2));
            case "syllables":
                return Compose(prompt, true, _ => SyllableWord(), index => index % 2 == 0 ? SyllableWord() : ConsonantWord(), _ => ConsonantWord());
            case "lengths":
                return Compose(prompt, false, _ => SyllableWord(), index => index % 7 == 3 ? LongWord(16) : SyllableWord(),
                    random.Next(2) == 0 ? _ => Crumb() : _ => LongWord(28));
            case "spelling":
            {
                // Every answer has its own text. In the same text a word with a mistake would always have more tokens.
                double target = Enumerable.Range(0, 3).Average(_ => _counter.GetLettersPerToken(Join(Misspell(PickText(TextSentences), MediumMistakes))));
                return (prompt, PickSpelling(0, target), PickSpelling(MediumMistakes, target), PickSpelling(BadMistakes, target));
            }

            case "wordorder":
            {
                string[][] sentences = [.. Enumerable.Range(0, TextSentences).Select(_ => PickText(1))];
                int wrong = random.Next(sentences.Length);
                return (prompt, JoinAll(sentences), JoinAll(sentences.Select((sentence, index) => index == wrong ? Swap(sentence) : sentence)), JoinAll(sentences.Select(Scramble)));
            }

            default:
            {
                string[] sentence = PickText(1);
                return (prompt, Join(sentence), Join(Swap(sentence)), speech.Say(Math.Min(stage, 3), 24 + random.Next(9), random, _tokens));
            }
        }
    }

    private string PickPrompt()
    {
        string[] unused = [.. SimplePrompts.Except(_recent)];
        return unused.Length > 0 ? unused[random.Next(unused.Length)] : SimplePrompts[random.Next(SimplePrompts.Length)];
    }

    private RatingTask CreateMistakeSearch()
    {
        string[] text = [];
        string[] wrong = [];
        int mistake = 0;
        // The word with the mistake should not be the one with the shortest tokens of the whole text.
        for (int attempt = 0; attempt < 12; attempt++)
        {
            text = PickText(TextSentences);
            wrong = Misspell(text, 1);
            mistake = Enumerable.Range(0, text.Length).First(index => text[index] != wrong[index]);
            double own = _counter.GetLettersPerToken(wrong[mistake]);
            if (wrong.Where((word, index) => index != mistake && word.Length >= 4).Count(word => _counter.GetLettersPerToken(word) <= own) >= 2)
            {
                break;
            }
        }

        return new RatingTask
        {
            Type = TaskType.FindMistake,
            Prompt = PickPrompt(),
            Answers = [new Answer(Join(wrong), 1)],
            MistakeWord = mistake,
        };
    }

    /// <summary>A dataset with a strong character can be heard when it makes up a large part of the mix.</summary>
    private string AddTone(string text, IReadOnlyDictionary<string, double> mix)
    {
        foreach ((string id, double share) in mix)
        {
            if (data.GetDataset(id).Tone is { } tone && share >= 0.3 && random.NextDouble() < share * 0.5
                && data.Tones.TryGetValue(tone, out List<string>? additions) && additions.Count > 0)
            {
                return text + " " + additions[random.Next(additions.Count)];
            }
        }

        return text;
    }

    /// <summary>The words of several sentences. Only the last one has no full stop, Join adds it.</summary>
    private string[] PickText(int sentences)
    {
        var chosen = new HashSet<string>();
        while (chosen.Count < Math.Min(sentences, data.Sentences.Count))
        {
            chosen.Add(data.Sentences[random.Next(data.Sentences.Count)]);
        }

        return string.Join(' ', chosen).TrimEnd('.').Split(' ');
    }

    private static string Join(string[] words) => string.Join(' ', words) + ".";

    private static string JoinAll(IEnumerable<string[]> sentences) => string.Join(' ', sentences.Select(Join));

    /// <summary>
    /// Three texts of random words with about the same length and the same share of known tokens.
    /// So only the order of the tokens shows which one is good.
    /// </summary>
    private (string Prompt, string Good, string Medium, string Bad) Compose(
        string prompt, bool hasSameWordLengths, Func<int, string> good, Func<int, string> medium, Func<int, string> bad)
    {
        int letters = 150 + random.Next(40);
        Func<int, string>[] kinds = [good, medium, bad];
        string[] samples = [.. kinds.Select(kind => string.Join(' ', Enumerable.Range(0, 20).Select(kind)))];
        double lettersPerToken = samples.Average(_counter.GetLettersPerToken);
        // Crumbs and endless words can not be made equal in everything, so all answers differ a bit more there.
        double jitter = hasSameWordLengths ? 0.05 : 0.2;
        double wordLength = hasSameWordLengths ? samples.Average(sample => sample.Split(' ').Average(word => word.Length)) : 0;
        string[] texts = [.. kinds.Select(kind => ComposeOne(kind, letters * GetJitter(jitter), lettersPerToken * GetJitter(jitter), wordLength))];
        return (prompt, texts[0], texts[1], texts[2]);
    }

    private double GetJitter(double size) => 1 + (2 * random.NextDouble() - 1) * size;

    /// <param name="wordLength">0 if the words may have any length.</param>
    private string ComposeOne(Func<int, string> createWord, double length, double lettersPerToken, double wordLength)
    {
        var words = new List<string>();
        int letters = 0;
        int tokens = 0;
        while (letters + words.Count < length)
        {
            var best = Enumerable.Range(0, WordChoices).Select(_ => createWord(words.Count)).Select(word => (Word: word, Tokens: _counter.Count(word)))
                .MinBy(choice =>
                {
                    double sum = letters + choice.Word.Length;
                    double difference = Math.Abs(sum / (tokens + choice.Tokens) / lettersPerToken - 1);
                    return wordLength <= 0 ? difference : difference + 0.4 * Math.Abs(sum / (words.Count + 1) / wordLength - 1);
                });
            int room = Math.Max(4, (int)length - letters - words.Count);
            string word = best.Word.Length > 12 && best.Word.Length > room ? best.Word[..room] : best.Word;
            words.Add(word);
            letters += word.Length;
            tokens += _counter.Count(word);
        }

        return string.Join(' ', words);
    }

    /// <summary>A known token, or a single letter if there is none.</summary>
    private string PickToken() => _knownTokens.Length > 0 ? _knownTokens[random.Next(_knownTokens.Length)] : Speech.CreateNoise(random, 1, 0);

    /// <param name="symbols">0: only letters, 1: exactly one symbol, 2: symbols everywhere between the letters.</param>
    private string NoiseWord(int symbols)
    {
        var parts = new List<string>();
        int length = 3 + random.Next(4);
        while (parts.Sum(part => part.Length) < length)
        {
            // Good and bad words have the same number of single characters, only these are symbols in the bad ones.
            parts.Add(random.Next(2) == 0 ? PickToken() : Speech.CreateNoise(random, 1, symbols == 2 ? 0.9 : 0));
        }

        if (symbols > 0 && !parts.Any(part => !char.IsAsciiLetter(part[0])))
        {
            parts.Insert(random.Next(parts.Count + 1), Speech.CreateNoise(random, 1, 1));
        }

        return string.Concat(parts);
    }

    /// <summary>A word that does not exist but can be pronounced.</summary>
    private string SyllableWord()
    {
        const string vowels = "aeiou";
        const string consonants = "bdfghklmnprstvw";
        for (int attempt = 0; attempt < 30; attempt++)
        {
            string word = "";
            for (int length = 2 + random.Next(6); word.Length < length;)
            {
                word += random.Next(2) == 0 ? PickToken()
                    : word.Length > 0 && !Speech.IsVowel(word[^1]) ? vowels[random.Next(vowels.Length)]
                    : consonants[random.Next(consonants.Length)];
            }

            if (word.Length <= 10 && Speech.CanBePronounced(word))
            {
                return word;
            }
        }

        return Speech.CreateSyllableWord(random, 1 + random.Next(2));
    }

    private string LongWord(int length)
    {
        string word = "";
        for (length += random.Next(length / 2); word.Length < length;)
        {
            word += SyllableWord();
        }

        return word;
    }

    private string Crumb()
    {
        string token = PickToken();
        return token.Length <= 2 && random.Next(3) > 0 ? token : Speech.CreateNoise(random, 1 + random.Next(3) / 2, 0);
    }

    /// <summary>At least four consonants in a row, nobody can pronounce that.</summary>
    private string ConsonantWord()
    {
        const string consonants = "bcdfghjklmnpqrstvwxz";
        string word = "";
        int length = 4 + random.Next(3);
        for (int part = 0; word.Length < length || Speech.GetLongestConsonants(word) < 4; part++)
        {
            string token = PickToken();
            // A token with a vowel may only stand at the beginning, otherwise the word would never end.
            bool fits = part == 0 ? token.Length <= 5 : !token.Any(Speech.IsVowel);
            word += fits && random.Next(3) > 0 ? token : consonants[random.Next(consonants.Length)];
        }

        return word;
    }

    /// <summary>A text with mistakes that has about the wanted letters per token.</summary>
    private string PickSpelling(int mistakes, double lettersPerToken)
    {
        double wanted = lettersPerToken * GetJitter(0.04);
        return Enumerable.Range(0, TextChoices).Select(_ => PickText(TextSentences))
            .Select(text => Join(mistakes == 0 ? text : Misspell(text, mistakes)))
            .MinBy(text => Math.Abs(_counter.GetLettersPerToken(text) - wanted))!;
    }

    private string[] Misspell(string[] sentence, int count)
    {
        string[] result = [.. sentence];
        int[] candidates = [.. Enumerable.Range(0, sentence.Length).Where(index => sentence[index].Length >= 4 && sentence[index].All(char.IsAsciiLetter))];
        if (candidates.Length == 0)
        {
            candidates = [sentence.Length - 1];
        }

        random.Shuffle(candidates);
        foreach (int index in candidates.Take(count))
        {
            result[index] = MisspellWord(sentence[index]);
        }

        return result;
    }

    /// <summary>
    /// A wrong word that needs about as many tokens as the right one. It must not be another real word, and it is best
    /// if it contains letters that never stand together in a real word.
    /// </summary>
    private string MisspellWord(string word)
    {
        int tokens = _counter.Count(word);
        var choices = Enumerable.Range(0, MistakeChoices).Select(_ => ChangeWord(word))
            .Where(wrong => wrong != word && !_realWords.Contains(wrong.ToLowerInvariant()))
            .Select(wrong => (Word: wrong, IsClear: GetParts(wrong.ToLowerInvariant()).Any(part => !_realParts.Contains(part)), Tokens: _counter.Count(wrong)))
            .ToArray();
        return choices.Length == 0 ? word + word[^1] + word[^1]
            : choices.OrderByDescending(choice => choice.IsClear).ThenBy(choice => Math.Abs(choice.Tokens - tokens)).First().Word;
    }

    private string ChangeWord(string word)
    {
        if (word.Length < 3)
        {
            return word + word[^1];
        }

        // The first letter stays, so the word can still be recognised.
        int position = 1 + random.Next(word.Length - 2);
        string token = PickToken();
        return random.Next(5) switch
        {
            0 => word[..position] + word[position + 1] + word[position] + word[(position + 2)..],
            1 => word.Remove(position, 1),
            2 when token.Length <= 3 && position + token.Length <= word.Length => word[..position] + token + word[(position + token.Length)..],
            3 when token.Length <= 2 => word.Insert(position, token),
            _ => word.Insert(position, "aeioutrn"[random.Next(8)].ToString()),
        };
    }

    /// <summary>All words that occur anywhere in the texts of the game.</summary>
    private static HashSet<string> FindRealWords(GameData data)
    {
        IEnumerable<string> texts = data.Sentences.Append(data.Corpus).Concat(data.DatasetTexts.Values.SelectMany(lines => lines))
            .Concat(data.RatingItems.Values.SelectMany(items => items).SelectMany(item => new[] { item.Good, item.Medium, item.Bad }));
        return [.. texts.SelectMany(text => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Select(word => word.Trim('.', ',', '!', '?', ':', ';', '"', '\'', '(', ')', '`').ToLowerInvariant()).Where(word => word.All(char.IsAsciiLetter))];
    }

    /// <summary>All groups of three letters, with the beginning and the end of the word.</summary>
    private static IEnumerable<string> GetParts(string word)
    {
        string text = $" {word} ";
        return Enumerable.Range(0, text.Length - 2).Select(start => text.Substring(start, 3));
    }

    /// <summary>Two neighbours change places.</summary>
    private string[] Swap(string[] sentence)
    {
        string[] result = [.. sentence];
        int index = result.Length > 3 ? 1 + random.Next(result.Length - 2) : result.Length - 2;
        (result[index], result[index + 1]) = (result[index + 1], result[index]);
        return result;
    }

    private string[] Scramble(string[] sentence)
    {
        string[] result = [.. sentence];
        for (int attempt = 0; attempt < 10; attempt++)
        {
            random.Shuffle(result);
            int moved = Enumerable.Range(0, result.Length).Count(index => result[index] != sentence[index]);
            if (moved >= result.Length - 1)
            {
                break;
            }
        }

        return result;
    }
}
