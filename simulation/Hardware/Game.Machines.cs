using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>Jobs of the machines and the size of the garage.</summary>
public sealed partial class Game
{
    // ---------- machines ----------

    /// <summary>Complete, switched on and with power.</summary>
    public bool IsRunning(Pc pc) => !State.IsFuseTripped && pc.IsOn && pc.IsComplete;

    /// <summary>Runs and has no job.</summary>
    public bool IsFree(Pc pc) => IsRunning(pc) && pc.Job.Type == MachineJobType.Free;

    /// <summary>A model has to fit into a single machine, memory is never added up.</summary>
    public ModelFit GetFit(double parameters, Pc pc)
    {
        double vram = GetVram([pc]);
        double ram = GetRam([pc]);
        return new ModelFit(parameters, vram, ram, vram > 0 && parameters <= (vram + ram) * 1.0001, Math.Clamp(1 - vram / Math.Max(1, parameters), 0, 1));
    }

    /// <summary>The fastest of these machines that can hold the model, null if there is none.</summary>
    public Pc? FindBestMachine(double parameters, IEnumerable<Pc> machines) => machines
        .Where(pc => GetFit(parameters, pc).Fits)
        .OrderByDescending(pc => GetTokensPerSecond(parameters, pc))
        .ThenByDescending(pc => GetVram([pc]))
        .FirstOrDefault();

    /// <summary>The biggest model that runs at full speed on one of the running machines.</summary>
    public double BestVram => RunningPcs.Select(pc => GetVram([pc])).DefaultIfEmpty(0).Max();

    /// <summary>0 for the first PC and for the first server. PCs and servers are counted separately.</summary>
    public int GetPlaceIndex(Pc pc) => State.Pcs.Where(other => other.Form == pc.Form).ToList().IndexOf(pc);

    /// <summary>"PC 2" or "Server 1".</summary>
    public string GetMachineName(Pc pc) => $"{(pc.Form == PartForms.Server ? "Server" : "PC")} {GetPlaceIndex(pc) + 1}";

    // ---------- jobs ----------

    /// <summary>The machine that trains, also while it is switched off.</summary>
    public Pc? TrainingMachine => State.Run is { } run && run.PcIndex >= 0 && run.PcIndex < State.Pcs.Count ? State.Pcs[run.PcIndex] : null;

    /// <summary>The machine with the job RSI, also while it is switched off or waits for a training.</summary>
    public Pc? RsiMachine => State.Pcs.Find(pc => pc.Job.Type == MachineJobType.Rsi);

    /// <summary>The finished model that works on this machine, null for a training or without a job.</summary>
    public AiModel? GetJobModel(Pc pc) => pc.Job.ModelId is { } id ? State.Models.Find(model => model.Id == id) : null;

    /// <summary>Why the job of a machine does not go on at the moment. Null if it works or has no job.</summary>
    public string? GetJobProblem(Pc pc)
    {
        if (pc.Job.Type == MachineJobType.Free)
        {
            return null;
        }

        if (pc.Job.Type == MachineJobType.TokenOptimize)
        {
            if (!IsRunning(pc))
            {
                return GetPowerProblem(pc) ?? $"{GetMachineName(pc)} is switched off";
            }

            if (State.Tokenizers.Count == 0)
            {
                return "No tokenizer exists";
            }

            return IsTokenOptimizePaused()
                ? State.Tokenizers.Count == 1 ? "The tokenizer is already optimized" : "All tokenizers are already optimized"
                : null;
        }

        double parameters = pc.Job.Type switch
        {
            MachineJobType.Training => State.Run?.Parameters ?? 0,
            MachineJobType.Contract => GetJobModel(pc) is { } hosted ? GetReleasedParameters(hosted) : 0,
            _ => GetJobModel(pc)?.Parameters ?? 0,
        };
        if (GetMachineProblem(pc, parameters) is { } problem)
        {
            return problem;
        }

        switch (pc.Job.Type)
        {
            case MachineJobType.Rsi:
                if (State.Run is not { } run)
                {
                    return "Waits for the next training";
                }

                return IsRsiGoalReached ? FormattableString.Invariant($"Goal reached (index {pc.Job.TargetIndex:0.#})")
                    : GetRsiFocuses(run, pc.Job).Count == 0 ? "The model in training has none of the chosen focuses"
                    : TrainingMachine is { } trains && GetJobProblem(trains) != null ? "The training is paused" : null;
            case MachineJobType.TokenSearch:
                return IsTokenSearchPaused()
                    ? State.Tokenizers.All(tokenizer => GetFreeSlots(tokenizer) <= 0)
                        ? State.Tokenizers.Count == 1 ? "The tokenizer is full" : "All tokenizers are full"
                        : "No useful tokens are left"
                    : null;
            case MachineJobType.Contract:
                if (GetJobModel(pc) is not { } contractModel)
                {
                    return "The model was deleted";
                }

                double tps = GetContractTokensPerSecond(contractModel, pc);
                return tps + 0.01 < pc.Job.ContractMinTps
                    ? $"Below speed target ({Math.Floor(tps):0} of {pc.Job.ContractMinTps:0} tok/s)"
                    : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Why a finished model cannot do RSI on this machine, null if it can. Also possible without a running training.
    /// The machine that already does RSI can be started again with another model or other focuses.
    /// </summary>
    public string? GetRsiProblem(AiModel model, Pc pc)
    {
        if (GetStartJobProblem(model, pc, MachineJobType.Rsi) is { } problem)
        {
            return problem;
        }

        return RsiMachine is { } other && other != pc ? $"{GetMachineName(other)} already does RSI" : null;
    }

    /// <param name="focusIds">What it may practise, empty for everything.</param>
    /// <param name="testEvery">Automatically run tests every so many ratings, 0 for off.</param>
    /// <param name="targetIndex">Pause RSI once a test reaches at least this index, 0 for off.</param>
    public bool StartRsi(AiModel model, Pc pc, IReadOnlyList<string> focusIds, int testEvery = 0, double targetIndex = 0)
    {
        if (GetRsiProblem(model, pc) != null)
        {
            return false;
        }

        if (Send(new StartRsi(model.Id, State.Pcs.IndexOf(pc), [.. focusIds], testEvery, targetIndex)))
        {
            return true;
        }

        pc.Job = new MachineJob
        {
            Type = MachineJobType.Rsi,
            ModelId = model.Id,
            FocusIds = [.. focusIds.Distinct()],
            TestEvery = Math.Max(0, testEvery),
            TargetIndex = Math.Max(0, targetIndex),
        };
        TidyJobs();
        return true;
    }

    /// <summary>Changes the running RSI of this machine. Null leaves a setting as it is.</summary>
    public bool ChangeRsi(Pc pc, IReadOnlyList<string>? focusIds = null, int? testEvery = null, double? targetIndex = null)
    {
        if (pc.Job.Type != MachineJobType.Rsi || GetJobModel(pc) is not { } model || GetRsiProblem(model, pc) != null)
        {
            return false;
        }

        if (Send(new ChangeRsi(State.Pcs.IndexOf(pc), model.Id, focusIds?.ToList(), testEvery, targetIndex)))
        {
            return true;
        }

        if (focusIds != null)
        {
            pc.Job.FocusIds = [.. focusIds.Distinct()];
        }

        pc.Job.TestEvery = Math.Max(0, testEvery ?? pc.Job.TestEvery);
        pc.Job.TargetIndex = Math.Max(0, targetIndex ?? pc.Job.TargetIndex);
        if (targetIndex > 0 && pc.Job.TestEvery == 0)
        {
            pc.Job.TestEvery = TestEveryForTarget;
        }

        return true;
    }

    /// <summary>Why a finished model cannot search for tokens on this machine, null if it can.</summary>
    public string? GetTokenSearchProblem(AiModel model, Pc pc) =>
        GetStartJobProblem(model, pc, MachineJobType.TokenSearch);

    public bool StartTokenSearch(AiModel model, Pc pc)
    {
        if (GetTokenSearchProblem(model, pc) != null)
        {
            return false;
        }

        if (Send(new StartTokenSearch(model.Id, State.Pcs.IndexOf(pc))))
        {
            return true;
        }

        pc.Job = new MachineJob { Type = MachineJobType.TokenSearch, ModelId = model.Id, TokenizerId = FindSearchTokenizer()?.Id };
        return true;
    }

    /// <summary>Ends RSI, token search, CPU optimizer or a hosting contract. A training only ends with FinishTraining.</summary>
    public void StopJob(Pc pc)
    {
        if (pc.Job.Type is MachineJobType.Rsi or MachineJobType.TokenSearch or MachineJobType.TokenOptimize or MachineJobType.Contract)
        {
            if (Send(new StopJob(State.Pcs.IndexOf(pc), pc.Job.Type, pc.Job.ModelId, pc.Job.ContractId)))
            {
                return;
            }

            pc.Job = new MachineJob();
            TidyJobs();
        }
    }

    // ---------- garage ----------

    public GarageSize Garage => Balance.Garages[State.GarageLevel];

    public GarageSize? NextGarage => State.GarageLevel + 1 < Balance.Garages.Count ? Balance.Garages[State.GarageLevel + 1] : null;

    /// <summary>Why the player cannot move into the next garage, null if it is possible.</summary>
    public string? GetGarageProblem()
    {
        if (NextGarage is not { } next)
        {
            return "This is the biggest garage";
        }

        if (State.BestParameters < next.UnlockedFrom)
        {
            return $"First train a model with {NumberTexts.Parameters(next.UnlockedFrom)}";
        }

        return State.Money < next.Price ? $"{NumberTexts.Money(next.Price - State.Money)} missing" : null;
    }

    /// <summary>All machines keep running and keep their jobs. The racks for servers come with the garage, empty.</summary>
    public bool BuyGarage()
    {
        if (GetGarageProblem() != null || NextGarage is not { } next || !Pay(next.Price, next.Name, new BuyGarage(State.GarageLevel)))
        {
            return false;
        }

        if (IsCopy)
        {
            return true;
        }

        State.GarageLevel++;
        while (CountMachines(PartForms.Server) < Garage.ServerPlaces)
        {
            State.Pcs.Add(Pc.CreateServer());
        }

        Report(GameEventType.GarageMoved, next.Name, State.GarageLevel);
        return true;
    }

    private int CountMachines(string form) => State.Pcs.Count(pc => pc.Form == form);

    /// <summary>Why this machine cannot work with a model of this size, null if it can.</summary>
    private string? GetMachineProblem(Pc pc, double parameters)
    {
        if (!IsRunning(pc))
        {
            return GetPowerProblem(pc) ?? $"{GetMachineName(pc)} is switched off";
        }

        return GetFit(parameters, pc).Fits ? null : $"The model does not fit into {GetMachineName(pc)}";
    }

    private string? GetStartJobProblem(AiModel model, Pc pc, MachineJobType type)
    {
        if (!State.Models.Contains(model))
        {
            return "This model was deleted";
        }

        return pc.Job.Type != MachineJobType.Free && pc.Job.Type != type ? GetBusyText(pc) : GetMachineProblem(pc, model.Parameters);
    }

    private string GetBusyText(Pc pc) => $"{GetMachineName(pc)} is busy with " + pc.Job.Type switch
    {
        MachineJobType.Training => "the training",
        MachineJobType.Rsi => "RSI",
        MachineJobType.TokenOptimize => "CPU token optimization",
        MachineJobType.Contract => "a hosting contract",
        _ => "a token search",
    };

    /// <summary>Ends jobs whose model, tokenizer or training is gone.</summary>
    private void TidyJobs()
    {
        foreach (Pc pc in State.Pcs)
        {
            bool isLost = pc.Job.Type switch
            {
                MachineJobType.Training => pc != TrainingMachine,
                MachineJobType.Rsi => GetJobModel(pc) == null,
                MachineJobType.TokenSearch => GetJobModel(pc) == null,
                MachineJobType.TokenOptimize => State.Tokenizers.Count == 0,
                MachineJobType.Contract => GetJobModel(pc) is not { WasReleased: true },
                _ => false,
            };
            if (isLost)
            {
                pc.Job = new MachineJob();
            }
            else if (pc.Job.Type is MachineJobType.TokenSearch or MachineJobType.TokenOptimize
                && pc.Job.TokenizerId != null && State.Tokenizers.All(tokenizer => tokenizer.Id != pc.Job.TokenizerId))
            {
                pc.Job.TokenizerId = null;
            }
        }

        State.Contracts.RemoveAll(contract => !State.Models.Any(model => model.Id == contract.ModelId && model.WasReleased));

        if (State.Run != null)
        {
            if (TrainingMachine is { Job.Type: not MachineJobType.Training } trains)
            {
                trains.Job = new MachineJob { Type = MachineJobType.Training };
            }
        }
    }

    private void StepTokenSearches(double seconds)
    {
        int limit = TokenLimit;
        foreach (Pc pc in State.Pcs)
        {
            if (pc.Job.Type != MachineJobType.TokenSearch || GetJobModel(pc) is not { } model || GetMachineProblem(pc, model.Parameters) != null)
            {
                continue;
            }

            if (FindSearchTokenizer(pc.Job.TokenizerId, limit) is not { } tokenizer)
            {
                // If one machine has nothing to search for, the others have nothing either.
                return;
            }

            pc.Job.TokenizerId = tokenizer.Id;
            StepTokenSearch(pc, pc.Job, model, tokenizer, seconds);
        }
    }
}
