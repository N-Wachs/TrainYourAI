using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Simulation.Training;

/// <summary>Counts tokens like TokenizerRules.SplitText, but only the number, which is fast even with thousands of tokens.</summary>
public sealed class TokenCounter(IEnumerable<string> tokens)
{
    private readonly List<string> _tokens = [.. tokens];

    public int Count(string text) => TokenizerRules.CountTextParts(text, _tokens);

    public double GetLettersPerToken(string text) => text.Count(letter => letter != ' ') / (double)Math.Max(1, Count(text));

    /// <summary>Everything about an answer that can be seen without reading it.</summary>
    public double[] Measure(string text) => [GetLettersPerToken(text), text.Length, Count(text)];
}

/// <summary>
/// Remembers how often the good answer of a focus could be found without reading it, by the longest tokens for example.
/// The next task is chosen so that no such trick works more often than guessing.
/// </summary>
public sealed class AnswerBalance
{
    private const int Measures = 3;
    private const int Tricks = 5;
    private const int Limits = 19;
    private const double Memory = 0.996;

    private readonly double[] _wins = new double[Measures * Tricks];
    private readonly double[] _singleWins = new double[Measures * Limits + 1];
    private readonly List<double>[] _seen = [.. Enumerable.Range(0, Measures).Select(_ => new List<double>())];
    private double[][] _limits = [];
    private bool _limitsFinalized;
    private double _count;
    private double _singleCount;

    /// <summary>How much a task would help the tricks, low is good.</summary>
    /// <param name="answers">What is visible of the good, the medium and the bad answer.</param>
    public double GetPenalty(double[][] answers)
    {
        double[] tricks = GetTricks(answers);
        double penalty = 0;
        for (int index = 0; index < tricks.Length; index++)
        {
            double difference = (_wins[index] + tricks[index]) / (_count + 1) - GetTarget(index);
            // Finding the good answer matters more than finding the bad one, and a trick that works too rarely does no harm.
            double weight = (index % Tricks) switch { 0 or 1 => difference > 0 ? 10 : 0.2, 2 => 0.5, _ => 0.1 };
            penalty += weight * difference * difference;
        }

        return penalty;
    }

    public void Add(double[][] answers)
    {
        double[] tricks = GetTricks(answers);
        for (int index = 0; index < tricks.Length; index++)
        {
            _wins[index] = _wins[index] * Memory + tricks[index];
        }

        _count = _count * Memory + 1;
    }

    /// <summary>For tasks with a single answer: which of the possible tasks to take, and whether to show its good or its bad answer.</summary>
    /// <param name="all">All tasks known of this focus. They show which values are usual.</param>
    public (int Choice, bool IsGood) ChooseSingle(IReadOnlyList<double[][]> choices, IReadOnlyList<double[][]> all, Random random)
    {
        if (!_limitsFinalized)
        {
            if (all.Count >= 20)
            {
                _limits = BuildLimits(all);
                _limitsFinalized = true;
            }
            else
            {
                foreach (double[][] answers in all)
                {
                    for (int measure = 0; measure < Measures; measure++)
                    {
                        _seen[measure].Add(answers[0][measure]);
                        _seen[measure].Add(answers[2][measure]);
                    }
                }

                _limits = [.. Enumerable.Range(0, Measures).Select(measure =>
                {
                    double[] values = [.. _seen[measure].Order()];
                    return Enumerable.Range(1, Limits).Select(part => values[values.Length * part / (Limits + 1)]).ToArray();
                })];
                if (_seen[0].Count >= 60)
                {
                    _limitsFinalized = true;
                }
            }
        }

        (int Choice, bool IsGood) best = Enumerable.Range(0, choices.Count * 2).Select(number => (Choice: number / 2, IsGood: number % 2 == 0))
            .OrderBy(_ => random.Next()).MinBy(single => GetSinglePenalty(choices[single.Choice][single.IsGood ? 0 : 2], single.IsGood));
        double[] shown = choices[best.Choice][best.IsGood ? 0 : 2];
        double[] tricks = GetSingleTricks(shown, best.IsGood);
        for (int index = 0; index < tricks.Length; index++)
        {
            _singleWins[index] = _singleWins[index] * Memory + tricks[index];
        }

        _singleCount = _singleCount * Memory + 1;
        return best;
    }

    private static double[][] BuildLimits(IReadOnlyList<double[][]> all) =>
        [.. Enumerable.Range(0, Measures).Select(measure =>
        {
            double[] values = [.. all.SelectMany(answers => new[] { answers[0][measure], answers[2][measure] }).Order()];
            return Enumerable.Range(1, Limits).Select(part => values[values.Length * part / (Limits + 1)]).ToArray();
        })];

    private double GetSinglePenalty(double[] answer, bool isGood) =>
        GetSingleTricks(answer, isGood).Select((trick, index) =>
        {
            double diff = (_singleWins[index] + trick) / (_singleCount + 1) - 0.5;
            double weight = 1.0;
            if (index < Measures * Limits)
            {
                int q = index % Limits;
                weight = q == Limits / 2 ? 12.0 : q is >= 7 and <= 11 ? 4.0 : 1.0;
            }

            return weight * diff * diff;
        }).Sum();

    /// <summary>Taking everything above a limit for good, with several limits, and always saying good.</summary>
    private double[] GetSingleTricks(double[] answer, bool isGood) =>
        [.. _limits.SelectMany((limits, measure) => limits.Select(limit => answer[measure] == limit ? 0.5 : answer[measure] > limit == isGood ? 1 : 0)), isGood ? 1 : 0];

    private static double GetTarget(int index) => index % Tricks == 2 ? 0.5 : 1 / 3.0;

    /// <summary>For every measure: good is highest, good is lowest, good is above bad, bad is highest, bad is lowest.</summary>
    private static double[] GetTricks(double[][] answers) => [.. Enumerable.Range(0, Measures).SelectMany(measure =>
    {
        double good = answers[0][measure];
        double bad = answers[2][measure];
        return new[]
        {
            GetShare(answers, measure, 0, 1), GetShare(answers, measure, 0, -1), good > bad ? 1 : good < bad ? 0 : 0.5,
            GetShare(answers, measure, 2, 1), GetShare(answers, measure, 2, -1),
        };
    })];

    /// <summary>1 if this answer has the highest value (lowest with direction -1), a share of it if several have the same.</summary>
    private static double GetShare(double[][] answers, int measure, int chosen, int direction)
    {
        double best = answers.Max(values => values[measure] * direction);
        return answers[chosen][measure] * direction < best ? 0 : 1.0 / answers.Count(values => values[measure] * direction == best);
    }
}
