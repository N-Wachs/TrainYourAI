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

    private readonly Queue<string> _recent = new();
    private string[] _knownTokens = [];
    private string[] _knownSyllables = [];

    /// <summary>Three tasks with different prompts, the player chooses which prompt to send.</summary>
    public List<RatingTask> CreateSuggestions(string focusId, double stage, IReadOnlyDictionary<string, double> mix, IReadOnlyList<string>? tokens = null)
    {
        // A model that knows nothing yet says random tokens of its tokenizer.
        _knownTokens = [.. (tokens ?? []).Where(token => token.All(char.IsAsciiLetterLower))];
        _knownSyllables = [.. _knownTokens.Where(token => token.Length > 1 && token.Any("aeiou".Contains))];
        var tasks = new List<RatingTask>();
        for (int attempt = 0; attempt < 60 && tasks.Count < 3; attempt++)
        {
            RatingTask task = Create(focusId, stage, mix);
            bool isKnown = tasks.Any(other => other.Prompt == task.Prompt) || (attempt < 40 && _recent.Contains(task.Prompt));
            if (!isKnown)
            {
                tasks.Add(task);
            }
        }

        foreach (RatingTask task in tasks)
        {
            _recent.Enqueue(task.Prompt);
        }

        while (_recent.Count > 24)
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

        (string prompt, string good, string medium, string bad) = CreateTexts(focusId, stage);
        List<Answer> answers = [new(good, 2), new(medium, 1), new(bad, 0)];
        if (focusId is not ("letters" or "syllables" or "lengths" or "syntax" or "translation" or "maths"))
        {
            answers = answers.ConvertAll(answer => answer with { Text = AddTone(answer.Text, mix) });
        }

        Answer[] shuffled = [.. answers];
        random.Shuffle(shuffled);
        TaskType type = dice < 0.55 ? TaskType.PickBest : dice < 0.78 ? TaskType.SortAnswers : TaskType.GoodOrBad;
        return new RatingTask
        {
            Type = type,
            Prompt = prompt,
            // Good or bad is only asked for clear cases.
            Answers = type == TaskType.GoodOrBad ? [random.Next(2) == 0 ? answers[0] : answers[2]] : [.. shuffled],
        };
    }

    private (string Prompt, string Good, string Medium, string Bad) CreateTexts(string focusId, double stage)
    {
        string prompt = SimplePrompts[random.Next(SimplePrompts.Length)];
        int words = 24 + random.Next(9);
        switch (focusId)
        {
            case "letters":
                return (prompt, Words(words, _ => NoiseWord(0)), Words(words, _ => NoiseWord(0.12)), Words(words, _ => NoiseWord(0.55)));
            case "syllables":
                return (prompt, Words(words, _ => SyllableWord()), Words(words, index => index % 2 == 0 ? SyllableWord() : ConsonantWord()), Words(words, _ => ConsonantWord()));
            case "lengths":
                return (prompt, Words(words, _ => SyllableWord()), Words(words, index => index % 7 == 3 ? SyllableWord(7) : SyllableWord()),
                    random.Next(2) == 0 ? Words(words * 2, _ => Speech.CreateNoise(random, 1, 0)) : Words(6, _ => SyllableWord(9)));
            case "spelling":
            {
                string[] text = PickText(TextSentences);
                return (prompt, Join(text), Join(Misspell(text, 2)), Join(Misspell(text, 9)));
            }

            case "wordorder":
            {
                string[][] sentences = [.. Enumerable.Range(0, TextSentences).Select(_ => PickText(1))];
                int wrong = random.Next(sentences.Length);
                return (prompt, JoinAll(sentences), JoinAll(sentences.Select((sentence, index) => index == wrong ? Swap(sentence) : sentence)), JoinAll(sentences.Select(Scramble)));
            }

            default:
            {
                if (!data.RatingItems.TryGetValue(focusId, out List<RatingItem>? items) || items.Count == 0)
                {
                    string[] sentence = PickText(1);
                    return (prompt, Join(sentence), Join(Swap(sentence)), speech.Say(Math.Min(stage, 3), words, random));
                }

                RatingItem item = items[random.Next(items.Count)];
                return (item.Prompt, item.Good, item.Medium, item.Bad);
            }
        }
    }

    private RatingTask CreateMistakeSearch()
    {
        string[] text = PickText(TextSentences);
        string[] wrong = Misspell(text, 1);
        int mistake = Enumerable.Range(0, text.Length).First(index => text[index] != wrong[index]);
        return new RatingTask
        {
            Type = TaskType.FindMistake,
            Prompt = SimplePrompts[random.Next(SimplePrompts.Length)],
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
        IEnumerable<string> chosen = Enumerable.Range(0, sentences).Select(_ => data.Sentences[random.Next(data.Sentences.Count)]);
        return string.Join(' ', chosen).TrimEnd('.').Split(' ');
    }

    private static string Join(string[] words) => string.Join(' ', words) + ".";

    private static string JoinAll(IEnumerable<string[]> sentences) => string.Join(' ', sentences.Select(Join));

    private static string Words(int count, Func<int, string> create) => string.Join(' ', Enumerable.Range(0, count).Select(create));

    private string NoiseWord(double symbolShare)
    {
        string word = "";
        for (int length = 3 + random.Next(4); word.Length < length;)
        {
            word += _knownTokens.Length > 0 && random.NextDouble() >= symbolShare && random.Next(3) > 0
                ? _knownTokens[random.Next(_knownTokens.Length)]
                : Speech.CreateNoise(random, 1, symbolShare);
        }

        return word;
    }

    private string SyllableWord(int syllables = 0)
    {
        return string.Concat(Enumerable.Range(0, syllables > 0 ? syllables : 1 + random.Next(2)).Select(_ =>
            _knownSyllables.Length > 0 && random.Next(2) == 0 ? _knownSyllables[random.Next(_knownSyllables.Length)] : Speech.CreateSyllableWord(random, 1)));
    }

    private string ConsonantWord()
    {
        const string consonants = "bcdfghjklmnpqrstvwxz";
        return string.Concat(Enumerable.Range(0, 3 + random.Next(4)).Select(_ => consonants[random.Next(consonants.Length)]));
    }

    private string[] Misspell(string[] sentence, int count)
    {
        string[] result = [.. sentence];
        int[] candidates = [.. Enumerable.Range(0, sentence.Length).Where(index => sentence[index].Length >= 4 && !sentence[index].EndsWith('.'))];
        if (candidates.Length == 0)
        {
            candidates = [sentence.Length - 1];
        }

        random.Shuffle(candidates);
        foreach (int index in candidates.Take(count))
        {
            string word = sentence[index];
            for (int attempt = 0; attempt < 20 && result[index] == word; attempt++)
            {
                result[index] = MisspellWord(word);
            }

            if (result[index] == word)
            {
                result[index] = word + word[^1];
            }
        }

        return result;
    }

    private string MisspellWord(string word)
    {
        if (word.Length < 3)
        {
            return word + word[^1];
        }

        // The first letter stays, so the word can still be recognised.
        int position = 1 + random.Next(word.Length - 2);
        return random.Next(3) switch
        {
            0 => word[..position] + word[position + 1] + word[position] + word[(position + 2)..],
            1 => word.Remove(position, 1),
            _ => word.Insert(position, "aeioutrn"[random.Next(8)].ToString()),
        };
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
