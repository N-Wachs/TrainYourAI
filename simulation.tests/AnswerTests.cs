using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>The answers are shown in coloured tokens. These tests make sure that nobody can rate them without reading.</summary>
public class AnswerTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Rounds = 130;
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
            List<RatingTask> tasks = CreateTasks(focusId, tokens, 7);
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

    private static List<RatingTask> CreateTasks(string focusId, string[] tokens, int seed)
    {
        ModelKind? kind = Data.Balance.Kinds.FirstOrDefault(kind => kind.Focuses.Contains(focusId));
        var mix = new Dictionary<string, double> { ["library"] = kind == null ? 1 : 0.4 };
        if (kind != null)
        {
            mix[Data.Balance.Datasets.Last(dataset => dataset.Kind == kind.Id).Id] = 0.6;
        }

        var maker = new TaskMaker(Data, Speech, new Random(seed));
        return [.. Enumerable.Range(0, Rounds).SelectMany(_ => maker.CreateSuggestions(focusId, Data.GetFocus(focusId).FromStage, mix, tokens))];
    }

    /// <summary>Tokenizers like in the game: from the most frequent letter groups of the texts to a thousand whole words.</summary>
    private static IEnumerable<(string Name, string[] Tokens)> CreateTokenLists(string focusId)
    {
        ModelKind? kind = Data.Balance.Kinds.FirstOrDefault(kind => kind.Focuses.Contains(focusId));
        string[] words = [.. Data.Balance.Datasets.Where(dataset => dataset.Kind == "general").Select(dataset => dataset.TextGroup).Distinct()
            .Concat(kind == null ? [] : [kind.Id])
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
