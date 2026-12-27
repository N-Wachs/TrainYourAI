namespace TrainYourAI.Simulation.Training;

/// <summary>Counts tokens like TokenizerRules.SplitText, but only the number, which is fast even with thousands of tokens.</summary>
public sealed class TokenCounter(IEnumerable<string> tokens)
{
    private readonly HashSet<string> _tokens = new(tokens, StringComparer.OrdinalIgnoreCase);
    private int _longest;

    public int Count(string text)
    {
        if (_longest == 0)
        {
            _longest = Math.Max(1, _tokens.Select(token => token.Length).DefaultIfEmpty(1).Max());
        }

        HashSet<string>.AlternateLookup<ReadOnlySpan<char>> known = _tokens.GetAlternateLookup<ReadOnlySpan<char>>();
        int count = 0;
        for (int position = 0; position < text.Length;)
        {
            if (text[position] == ' ')
            {
                position++;
                continue;
            }

            int end = text.IndexOf(' ', position);
            int length = Math.Min(_longest, (end < 0 ? text.Length : end) - position);
            while (length > 1 && !known.Contains(text.AsSpan(position, length)))
            {
                length--;
            }

            position += length;
            count++;
        }

        return count;
    }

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
    private const double Memory = 0.985;

    private readonly double[] _wins = new double[Measures * Tricks];
    private readonly double[] _singleWins = new double[Measures + 1];
    private readonly double[] _usual = new double[Measures];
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
            double weight = (index % Tricks) switch { 0 or 1 => difference > 0 ? 3 : 0.3, 2 => 1, _ => 0.2 };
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
        for (int measure = 0; measure < Measures; measure++)
        {
            double middle = (answers[0][measure] + answers[2][measure]) / 2;
            _usual[measure] = _count < 1.5 ? middle : _usual[measure] + (middle - _usual[measure]) / Math.Min(_count, 30);
        }
    }

    /// <summary>For tasks with a single answer: is it better to show the good or the bad one?</summary>
    public bool ChooseGood(double[][] answers, Random random)
    {
        double good = GetSinglePenalty(answers[0], true);
        double bad = GetSinglePenalty(answers[2], false);
        bool isGood = Math.Abs(good - bad) < 1e-9 ? random.Next(2) == 0 : good < bad;
        double[] tricks = GetSingleTricks(answers[isGood ? 0 : 2], isGood);
        for (int index = 0; index < tricks.Length; index++)
        {
            _singleWins[index] = _singleWins[index] * Memory + tricks[index];
        }

        _singleCount = _singleCount * Memory + 1;
        return isGood;
    }

    private double GetSinglePenalty(double[] answer, bool isGood) =>
        GetSingleTricks(answer, isGood).Select((trick, index) => Math.Pow((_singleWins[index] + trick) / (_singleCount + 1) - 0.5, 2)).Sum();

    /// <summary>Taking everything above the usual value for good, and always saying good.</summary>
    private double[] GetSingleTricks(double[] answer, bool isGood) =>
        [.. Enumerable.Range(0, Measures).Select(measure => answer[measure] > _usual[measure] == isGood ? 1.0 : 0), isGood ? 1 : 0];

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
