using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>What the player has chosen for the next training. The shares of the datasets always sum to 100.</summary>
public sealed class TrainingPlan
{
    public const int MaxDatasets = 8;

    private const double LeastShare = 1;

    private readonly List<(string Id, double Share)> _mix = [];

    /// <summary>Place of the size slider, 0 to 1.</summary>
    public double SizeShare { get; set; } = -1;

    /// <summary>The machine that shall train, null while no machine is free.</summary>
    public Pc? Machine { get; set; }

    public int TokenizerId { get; set; }

    /// <summary>The kind whose datasets are shown for adding.</summary>
    public string ShownKind { get; set; } = "general";

    public IReadOnlyList<(string Id, double Share)> Mix => _mix;

    public IReadOnlyDictionary<string, double> CreateMix() => _mix.ToDictionary(entry => entry.Id, entry => entry.Share / 100);

    public bool Contains(string id) => _mix.Exists(entry => entry.Id == id);

    public void Toggle(string id)
    {
        int index = _mix.FindIndex(entry => entry.Id == id);
        if (index >= 0)
        {
            if (_mix.Count > 1)
            {
                _mix.RemoveAt(index);
                Scale(100, -1);
            }
        }
        else if (_mix.Count < MaxDatasets)
        {
            double share = 100.0 / (_mix.Count + 1);
            _mix.Add((id, share));
            Scale(100 - share, _mix.Count - 1);
        }
    }

    /// <summary>The others share what is left and keep their relation to each other.</summary>
    public void SetShare(string id, double share)
    {
        int index = _mix.FindIndex(entry => entry.Id == id);
        if (index < 0 || _mix.Count < 2)
        {
            return;
        }

        share = Math.Clamp(Math.Round(share), LeastShare, 100 - LeastShare * (_mix.Count - 1));
        _mix[index] = (id, share);
        Scale(100 - share, index);
    }

    /// <summary>Whole percents that sum to exactly 100.</summary>
    public int[] GetPercents()
    {
        int[] percents = [.. _mix.Select(entry => (int)Math.Floor(entry.Share))];
        int missing = 100 - percents.Sum();
        foreach (int index in Enumerable.Range(0, _mix.Count).OrderByDescending(index => _mix[index].Share - percents[index]).Take(missing))
        {
            percents[index]++;
        }

        return percents;
    }

    /// <param name="fixedIndex">This dataset keeps its share, -1 for none.</param>
    private void Scale(double total, int fixedIndex)
    {
        double[] shares = [.. _mix.Select((entry, index) => index == fixedIndex ? 0 : Math.Max(LeastShare, entry.Share))];
        double sum = shares.Sum();
        // What the smallest shares get too much is taken from the others.
        bool[] isLeast = [.. shares.Select(share => share > 0 && share / sum * total < LeastShare)];
        double left = total - isLeast.Count(least => least) * LeastShare;
        double rest = shares.Where((_, index) => !isLeast[index]).Sum();
        for (int index = 0; index < _mix.Count; index++)
        {
            if (index != fixedIndex)
            {
                _mix[index] = (_mix[index].Id, isLeast[index] ? LeastShare : shares[index] / rest * left);
            }
        }
    }
}
