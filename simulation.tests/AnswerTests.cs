using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>The answers are shown in coloured tokens. These tests make sure that nobody can rate them without reading.</summary>
public class AnswerTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Rounds = 200;
    private const int WrittenRounds = 500;
    private const double PickLimit = 0.45;
    private const double GoodOrBadLimit = 0.6;

    private static readonly GameData Data = TestGames.Data;
    private static readonly Speech Speech = new(Data);
    private static readonly string[] Measures = ["letters per token", "length", "tokens"];

    public static IEnumerable<object[]> FocusIds => Data.Balance.Focuses.Select(focus => new object[] { focus.Id });

    [Theory]
    [MemberData(nameof(FocusIds))]
    public void NobodyCanRateWithoutReading(string focusId)
    {
        var failures = new List<string>();
        foreach ((string name, string[] tokens) in CreateTokenLists(focusId))
        {
            var counter = new TokenCounter(tokens);
            List<RatingTask> tasks = CreateTasks(focusId, tokens, 7, Data.RatingItems.ContainsKey(focusId) ? WrittenRounds : Rounds);
            List<double[][]> picks = [.. tasks.Where(task => task.Type is TaskType.PickBest or TaskType.SortAnswers)
                .Select(task => task.Answers.OrderByDescending(answer => answer.Grade).Select(answer => counter.Measure(answer.Text)).ToArray())];
            List<(double[] Values, bool IsGood)> singles = [.. tasks.Where(task => task.Type == TaskType.GoodOrBad)
                .Select(task => (counter.Measure(task.Answers[0].Text), task.Answers[0].Grade == 2))];
            string line = $"{focusId,-12} {name,-6}";
            for (int measure = 0; measure < Measures.Length; measure++)
            {
                double highest = picks.Average(answers => GetWin(answers, measure, 1));
                double lowest = picks.Average(answers => GetWin(answers, measure, -1));
                double single = GetSingleWins(singles, measure);
                line += $" | {highest,4:P0} {lowest,4:P0} {single,4:P0}";
                if (Math.Max(highest, lowest) > PickLimit || single > GoodOrBadLimit)
                {
                    failures.Add($"{name}, {Measures[measure]}: highest {highest:P0}, lowest {lowest:P0}, good or bad {single:P0}");
                }
            }

            output.WriteLine(line);
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Theory]
    [MemberData(nameof(FocusIds))]
    public void EveryTaskHasOneSolution(string focusId)
    {
        foreach (string[] tokens in CreateTokenLists(focusId).Select(list => list.Tokens).Append([]).Append(["the", "();", "über", "a1"]))
        {
            foreach (RatingTask task in CreateTasks(focusId, tokens, 3))
            {
                Assert.All(task.Answers, answer => Assert.False(string.IsNullOrWhiteSpace(answer.Text)));
                if (task.Type is TaskType.PickBest or TaskType.SortAnswers)
                {
                    Assert.Equal([0, 1, 2], task.Answers.Select(answer => answer.Grade).Order());
                    Assert.Equal(3, task.Answers.Select(answer => answer.Text).Distinct().Count());
                }
                else if (task.Type == TaskType.GoodOrBad)
                {
                    Assert.Contains(Assert.Single(task.Answers).Grade, [0, 2]);
                }
                else
                {
                    Assert.InRange(task.MistakeWord, 0, task.Answers[0].Text.Split(' ').Length - 1);
                }
            }
        }
    }

    [Fact]
    public void NoiseCanBeJudgedByReading()
    {
        foreach (string[] tokens in CreateTokenLists("letters").Select(list => list.Tokens).Append([]))
        {
            foreach (RatingTask task in CreateTasks("letters", tokens, 5))
            {
                Assert.All(task.Answers, answer =>
                {
                    int symbols = answer.Text.Count(letter => letter != ' ' && !char.IsAsciiLetter(letter));
                    Assert.True(answer.Grade switch { 2 => symbols == 0, 1 => symbols is > 0 and < 12, _ => symbols > 15 }, answer.Text);
                });
            }

            foreach (RatingTask task in CreateTasks("syllables", tokens, 5))
            {
                Assert.All(task.Answers, answer =>
                {
                    string[] words = answer.Text.Split(' ');
                    int impossible = words.Count(word => Speech.GetLongestConsonants(word) >= 4);
                    Assert.True(answer.Grade switch { 2 => impossible == 0, 1 => impossible > 0 && impossible < words.Length, _ => impossible == words.Length }, answer.Text);
                });
            }

            foreach (RatingTask task in CreateTasks("lengths", tokens, 5))
            {
                Assert.All(task.Answers, answer =>
                {
                    double average = answer.Text.Split(' ').Average(word => word.Length);
                    int longest = answer.Text.Split(' ').Max(word => word.Length);
                    Assert.True(answer.Grade switch { 2 => average is > 2 and < 12 && longest < 16, 1 => longest is >= 12 and < 40, _ => average is <= 2 or > 20 }, answer.Text);
                });
            }
        }
    }

    [Fact]
    public void MistakesAreNoRealWords()
    {
        HashSet<string> real = [.. Data.Sentences.SelectMany(sentence => sentence.TrimEnd('.').Split(' ')).Select(word => word.ToLowerInvariant())];
        foreach (string[] tokens in CreateTokenLists("spelling").Select(list => list.Tokens))
        {
            foreach (RatingTask task in CreateTasks("spelling", tokens, 5))
            {
                foreach (Answer answer in task.Answers)
                {
                    string[] words = answer.Text.Split(' ');
                    int wrong = words.Count(word => !real.Contains(word.TrimEnd('.').ToLowerInvariant()));
                    (int from, int to) = task.Type == TaskType.FindMistake ? (1, 1) : answer.Grade switch { 2 => (0, 0), 1 => (3, 3), _ => (7, 9) };
                    Assert.InRange(wrong, from, to);
                    Assert.True(task.Type != TaskType.FindMistake || !real.Contains(words[task.MistakeWord].TrimEnd('.').ToLowerInvariant()));
                }
            }
        }
    }

    [Fact]
    public void CounterCountsLikeTheTokenizer()
    {
        foreach ((_, string[] tokens) in CreateTokenLists("syntax"))
        {
            var counter = new TokenCounter(tokens);
            Assert.All(Data.RatingItems["syntax"], item => Assert.Equal(TokenizerRules.SplitText(item.Good, tokens).Count, counter.Count(item.Good)));
        }
    }

    // ---------- datasets ----------

    [Fact]
    public void SomethingNewUnlocksUntilTheEnd()
    {
        const double end = 1e15;
        List<Dataset> all = [.. Data.GetUnlockedDatasets(end).OrderBy(dataset => dataset.UnlockedFrom)];
        foreach (Dataset dataset in all)
        {
            output.WriteLine($"{Texts.NumberTexts.Parameters(dataset.UnlockedFrom),7} | {Data.GetModelKind(dataset.Kind).Name,-12} | {dataset.Name} | {dataset.Price:0} | {dataset.Supports:0}");
            Assert.Equal(dataset, Data.GetDataset(dataset.Id));
            Assert.True(Data.DatasetTexts.ContainsKey(dataset.TextGroup));
        }

        Assert.Equal(all.Count, all.Select(dataset => dataset.Id).Distinct().Count());
        Assert.Equal(all.Count, all.Select(dataset => dataset.Name).Distinct().Count());
        double[] unlocks = [.. all.Select(dataset => dataset.UnlockedFrom).Where(from => from > 0).Append(end)];
        for (int index = 1; index < unlocks.Length; index++)
        {
            // At first there are only a few kinds, later they take turns.
            double limit = unlocks[index - 1] < 1e6 ? 8 : unlocks[index - 1] < 1e9 ? 2.5 : unlocks[index - 1] < 1e13 ? 2 : 1.5;
            Assert.True(unlocks[index] / unlocks[index - 1] <= limit, $"Nothing new between {unlocks[index - 1]:0.0e0} and {unlocks[index]:0.0e0}");
        }
    }

    [Fact]
    public void EveryKindGoesOnAndGrows()
    {
        Assert.Equal(["general", "story", "languages", "homework", "assistant", "code", "researcher", "medicine"],
            Data.Balance.Datasets.GroupBy(dataset => dataset.Kind).OrderBy(group => group.Min(dataset => dataset.UnlockedFrom)).Select(group => group.Key));
        foreach (ModelKind kind in Data.Balance.Kinds)
        {
            List<Dataset> sets = [.. Data.Balance.Datasets.Where(dataset => dataset.Kind == kind.Id)];
            Assert.True(sets.Count >= 3);
            sets.AddRange(Enumerable.Range(0, 20).Select(index => Data.GetDataset(GameData.GetFutureId(kind.Id, index))));
            for (int index = 1; index < sets.Count; index++)
            {
                Assert.True(sets[index].Supports > sets[index - 1].Supports && sets[index].Price > sets[index - 1].Price, sets[index].Id);
                Assert.True(sets[index].UnlockedFrom >= sets[index - 1].UnlockedFrom, sets[index].Id);
                // A model of half a specialist's data must be big enough to unlock the next dataset, for General even without a mix.
                Assert.True(sets[index].UnlockedFrom <= sets[index - 1].Supports * (kind.Id == "general" ? 0.5 : 2.5), sets[index].Id);
            }
        }

        Assert.Equal("future0", GameData.GetFutureId("general", 0));
        Assert.Throws<InvalidOperationException>(() => Data.GetDataset("nothing_future0"));
    }

    [Fact]
    public void EndlessDatasetsCanBeBought()
    {
        Game game = TestGames.Create();
        game.State.BestParameters = 1e14;
        game.State.Money = 1e15;
        string id = GameData.GetFutureId("medicine", 0);
        Assert.Contains(game.GetOfferedDatasets(), dataset => dataset.Id == id);
        Assert.True(game.BuyDataset(id));
        Assert.False(game.BuyDataset(id));
        for (int step = 0; step < 6000 && !game.OwnsDataset(id); step++)
        {
            game.Step(0.1);
        }

        Assert.True(game.OwnsDataset(id));
        Assert.Contains(id, Game.Load(Data, game.Save()).State.DatasetIds);
    }

    /// <summary>1 if the best answer has the highest (or lowest) value. If several have the same value, the cheater has to guess.</summary>
    private static double GetWin(double[][] answers, int measure, int direction)
    {
        double best = answers.Max(values => values[measure] * direction);
        int equal = answers.Count(values => values[measure] * direction > best - 1e-9);
        return answers[0][measure] * direction > best - 1e-9 ? 1.0 / equal : 0;
    }

    /// <summary>The cheater knows the usual value and takes everything above (or everything below) for good.</summary>
    private static double GetSingleWins(List<(double[] Values, bool IsGood)> singles, int measure)
    {
        double[] sorted = [.. singles.Select(single => single.Values[measure]).Order()];
        double usual = sorted[sorted.Length / 2];
        double wins = singles.Average(single => single.Values[measure] == usual ? 0.5 : single.Values[measure] > usual == single.IsGood ? 1 : 0);
        return Math.Max(wins, 1 - wins);
    }

    private static List<RatingTask> CreateTasks(string focusId, string[] tokens, int seed, int rounds = 40)
    {
        ModelKind? kind = Data.Balance.Kinds.FirstOrDefault(kind => kind.Focuses.Contains(focusId));
        var mix = new Dictionary<string, double> { ["library"] = kind == null ? 1 : 0.4 };
        if (kind != null)
        {
            mix[Data.Balance.Datasets.Last(dataset => dataset.Kind == kind.Id).Id] = 0.6;
        }

        var maker = new TaskMaker(Data, Speech, new Random(seed));
        return [.. Enumerable.Range(0, rounds).SelectMany(_ => maker.CreateSuggestions(focusId, Data.GetFocus(focusId).FromStage, mix, tokens))];
    }

    /// <summary>Tokenizers like in the game: from the most frequent letter groups of the texts to a thousand whole words.</summary>
    private static IEnumerable<(string Name, string[] Tokens)> CreateTokenLists(string focusId)
    {
        ModelKind? kind = Data.Balance.Kinds.FirstOrDefault(kind => kind.Focuses.Contains(focusId));
        string[] words = [.. Data.Balance.Datasets.Where(dataset => dataset.Kind == "general" || (kind != null && dataset.Kind == kind.Id))
            .Select(dataset => dataset.TextGroup).Distinct()
            .SelectMany(group => Data.DatasetTexts[group]).SelectMany(line => line.Split(' ')).Where(word => word.Length > 0)];
        yield return ("20", GetFrequent(words.SelectMany(word => GetParts(word, 2, 2)), 20));
        yield return ("100", GetFrequent(words.SelectMany(word => GetParts(word, 2, 4)), 100));
        yield return ("1000", GetFrequent(words, 1000));
    }

    private static IEnumerable<string> GetParts(string word, int shortest, int longest) =>
        Enumerable.Range(shortest, longest - shortest + 1).SelectMany(length =>
            Enumerable.Range(0, Math.Max(0, word.Length - length + 1)).Select(start => word.Substring(start, length)));

    private static string[] GetFrequent(IEnumerable<string> parts, int count) =>
        [.. parts.GroupBy(part => part).OrderByDescending(group => group.Count() * (group.Key.Length - 1)).ThenBy(group => group.Key, StringComparer.Ordinal)
            .Take(count).Select(group => group.Key)];
}
