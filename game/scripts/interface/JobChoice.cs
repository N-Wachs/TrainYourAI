using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>What the player has chosen for the next job of a machine.</summary>
public sealed class JobChoice
{
    /// <summary>RSI or token search, null until the player or the page has chosen one.</summary>
    public MachineJobType? Type { get; set; }

    public int ModelId { get; set; }

    public int TokenizerId { get; set; }

    /// <summary>What RSI may practise, empty for everything.</summary>
    public List<string> FocusIds { get; set; } = [];

    /// <summary>RSI: automatically run tests every so many ratings, 0 for off.</summary>
    public int TestEvery { get; set; }

    /// <summary>RSI: pause once a test reaches at least this index, 0 for off.</summary>
    public double TargetIndex { get; set; }

    /// <summary>Another machine: what fits there is different. The tokenizer stays.</summary>
    public void Reset()
    {
        Type = null;
        ModelId = 0;
        FocusIds = [];
        TestEvery = 0;
        TargetIndex = 0;
    }
}
