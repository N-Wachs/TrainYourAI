using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>Jobs of the machines and the size of the garage.</summary>
public sealed partial class Game
{
    private const string NotBuilt = "Not built yet";

    /// <summary>A model has to fit into a single machine, memory is never added up.</summary>
    public ModelFit GetFit(double parameters, Pc pc)
    {
        double vram = GetVram([pc]);
        double ram = GetRam([pc]);
        return new ModelFit(parameters, vram, ram, vram > 0 && parameters <= (vram + ram) * 1.0001, Math.Clamp(1 - vram / Math.Max(1, parameters), 0, 1));
    }

    /// <summary>0 for the first PC and for the first server. PCs and servers are counted separately.</summary>
    public int GetPlaceIndex(Pc pc) => State.Pcs.Where(other => other.Form == pc.Form).ToList().IndexOf(pc);

    /// <summary>"PC 2" or "Server 1".</summary>
    public string GetMachineName(Pc pc) => $"{(pc.Form == PartForms.Server ? "Server" : "PC")} {GetPlaceIndex(pc) + 1}";

    public GarageSize Garage => Balance.Garages[State.GarageLevel];

    public GarageSize? NextGarage => State.GarageLevel + 1 < Balance.Garages.Count ? Balance.Garages[State.GarageLevel + 1] : null;

    // Package A fills in everything below.

    /// <summary>Why a finished model cannot do RSI on this machine, null if it can. Also possible without a running training.</summary>
    public string? GetRsiProblem(AiModel model, Pc pc) => NotBuilt;

    /// <param name="focusIds">What it may practise, empty for everything.</param>
    public bool StartRsi(AiModel model, Pc pc, IReadOnlyList<string> focusIds) => false;

    /// <summary>Why a finished model cannot search for tokens on this machine, null if it can.</summary>
    public string? GetTokenSearchProblem(AiModel model, Pc pc, Tokenizer tokenizer) => NotBuilt;

    public bool StartTokenSearch(AiModel model, Pc pc, Tokenizer tokenizer) => false;

    /// <summary>Ends RSI or a token search. A training only ends with FinishTraining.</summary>
    public void StopJob(Pc pc)
    {
    }

    /// <summary>Why the player cannot move into the next garage, null if it is possible.</summary>
    public string? GetGarageProblem() => NotBuilt;

    public bool BuyGarage() => false;

    public PcPlace? NextServerPlace => null;

    public bool BuyServerPlace() => false;
}
