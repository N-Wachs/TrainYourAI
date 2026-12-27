using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>Finished models that search for tokens. Package B fills this in.</summary>
public sealed partial class Game
{
    /// <summary>Seconds a model needs for one attempt on this machine.</summary>
    public double GetTokenSearchSeconds(AiModel model, Pc pc) => 0;

    /// <summary>Chance of an attempt, 0 to 1, compared with the biggest finished model.</summary>
    public double GetTokenSearchChance(AiModel model) => 0;

    /// <summary>True if the tokenizer is full and has no useless tokens that could be replaced.</summary>
    public bool IsTokenSearchPaused(Tokenizer tokenizer) => false;

    /// <summary>One step of a machine that searches. Only called while the machine runs and model and tokenizer exist.</summary>
    private void StepTokenSearch(Pc pc, MachineJob job, AiModel model, Tokenizer tokenizer, double seconds)
    {
    }
}
