using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>
/// Company hosting contracts: unlocked from Garage 2 on, companies request one of the player's published models
/// (at its released quantized size) to be hosted on a machine for 5-10 minutes with a minimum tok/s requirement.
/// </summary>
public sealed partial class Game
{
    public const int ContractUnlockGarage = 1;
    public const int MaxOpenContracts = 4;

    private const double ContractRefreshSeconds = 45;
    private const double ContractOfferLifetime = 540;

    internal static readonly (string Company, string Task, string Kind)[] ContractTemplates =
    [
        ("Vektor Logistics", "Route assistant API", GameData.GeneralKind),
        ("Nordic Support AG", "Ticket triage API", GameData.GeneralKind),
        ("Kestrel DevTools", "IDE autocomplete batch", "code"),
        ("Ironclad CI", "Code review pipeline", "code"),
        ("Fable Studios", "NPC dialogue pass", "story"),
        ("Loom Publishing", "Draft copy helper", "story"),
        ("Polyglot Cloud", "Live translation relay", "languages"),
        ("Meridian Docs", "Multilingual support", "languages"),
        ("Campus Spark", "Study tutor backend", "homework"),
        ("Apex Desk", "Executive inbox helper", "assistant"),
        ("Helios BioLabs", "Paper summary cluster", "researcher"),
        ("Strata Analytics", "Literature synthesis", "researcher"),
        ("CareLine Clinic", "Triage note assistant", "medicine"),
        ("MedBridge Systems", "Clinical coding batch", "medicine"),
    ];

    private static readonly double[] ContractDurations = [300, 360, 420, 480, 540, 600];

    /// <summary>Contracts unlock once the player has moved to Garage 2 (where PC 3 becomes available).</summary>
    public bool AreContractsUnlocked => State.GarageLevel >= ContractUnlockGarage;

    /// <summary>Effective size of a model as it was released (quantized parameter size).</summary>
    public double GetReleasedParameters(AiModel model)
    {
        double share = model.LayerBits.Length > 0 ? model.LayerBits.Sum() / (16.0 * model.LayerBits.Length) : 1.0;
        return Math.Max(1000, model.Parameters * share);
    }

    /// <summary>Tokens per second this machine achieves when hosting a published model at its released quantized size.</summary>
    public double GetContractTokensPerSecond(AiModel model, Pc pc) =>
        GetTokensPerSecond(GetReleasedParameters(model), pc);

    /// <summary>Whether a machine with this speed is fast enough for a contract. Hardly visible differences do not count.</summary>
    public static bool IsFastEnough(double tokensPerSecond, double needed) => tokensPerSecond + 0.01 >= needed;

    /// <summary>Why a machine cannot start this hosting contract, null if it can.</summary>
    public string? GetContractProblem(HostingContract contract, Pc pc)
    {
        if (!AreContractsUnlocked)
        {
            return "Contracts unlock in Garage 2";
        }

        if (!State.Contracts.Contains(contract))
        {
            return "This contract is no longer available";
        }

        AiModel? model = State.Models.Find(other => other.Id == contract.ModelId && other.WasReleased);
        if (model == null)
        {
            return "The requested model is no longer on your SSD";
        }

        if (pc.Job.Type != MachineJobType.Free)
        {
            return GetBusyText(pc);
        }

        double size = GetReleasedParameters(model);
        if (GetMachineProblem(pc, size) is { } problem)
        {
            return problem;
        }

        double tps = GetTokensPerSecond(size, pc);
        return IsFastEnough(tps, contract.MinTokensPerSecond)
            ? null : $"Too slow ({Math.Floor(tps):0} of {contract.MinTokensPerSecond:0} tok/s)";
    }

    /// <summary>Assigns a free machine to host the requested published model for the contract duration.</summary>
    public bool StartContract(HostingContract contract, Pc pc)
    {
        if (GetContractProblem(contract, pc) != null)
        {
            return false;
        }

        if (Send(new StartContract(contract.Id, State.Pcs.IndexOf(pc))))
        {
            return true;
        }

        State.Contracts.Remove(contract);
        pc.Job = new MachineJob
        {
            Type = MachineJobType.Contract,
            ModelId = contract.ModelId,
            ContractId = contract.Id,
            ContractCompany = contract.Company,
            ContractTask = contract.Task,
            ContractDuration = contract.Duration,
            ContractElapsed = 0,
            ContractMinTps = contract.MinTokensPerSecond,
            ContractPayout = contract.Payout,
        };
        return true;
    }

    /// <summary>True if a machine is currently hosting a contract and meets its speed requirement.</summary>
    public bool IsContractMeetingSpeed(Pc pc)
    {
        if (pc.Job.Type != MachineJobType.Contract || !IsRunning(pc) || GetJobModel(pc) is not { } model)
        {
            return false;
        }

        return IsFastEnough(GetContractTokensPerSecond(model, pc), pc.Job.ContractMinTps);
    }

    private void StepContracts(double seconds)
    {
        // 1. Advance active hosting jobs.
        foreach (Pc pc in State.Pcs)
        {
            if (pc.Job.Type != MachineJobType.Contract)
            {
                continue;
            }

            if (GetJobModel(pc) is not { WasReleased: true } model)
            {
                pc.Job = new MachineJob();
                continue;
            }

            if (!IsRunning(pc) || !IsContractMeetingSpeed(pc))
            {
                continue;
            }

            pc.Job.ContractElapsed += seconds;
            if (pc.Job.ContractElapsed >= pc.Job.ContractDuration)
            {
                double payout = pc.Job.ContractPayout;
                string label = $"{pc.Job.ContractCompany} ({model.Name})";
                State.Money += payout;
                pc.Job = new MachineJob();
                Report(GameEventType.ContractCompleted, label, payout);
            }
        }

        // 2. Refresh open offers once unlocked.
        if (!AreContractsUnlocked)
        {
            return;
        }

        State.Contracts.RemoveAll(contract =>
        {
            contract.ExpiresIn -= seconds;
            return contract.ExpiresIn <= 0 || !State.Models.Any(model => model.Id == contract.ModelId && model.WasReleased);
        });

        if (State.Contracts.Count >= MaxOpenContracts)
        {
            return;
        }

        State.SecondsToContract -= seconds;
        if (State.SecondsToContract > 0)
        {
            return;
        }

        if (TryCreateContract() is { } created)
        {
            State.Contracts.Add(created);
            State.SecondsToContract = State.Contracts.Count < 2 ? 8 : ContractRefreshSeconds;
            Report(GameEventType.ContractArrived, created.Company, created.Payout);
        }
        else
        {
            State.SecondsToContract = 15;
        }
    }

    private HostingContract? TryCreateContract()
    {
        List<AiModel> published = [.. State.Models.Where(model => model.WasReleased)];
        if (published.Count == 0)
        {
            return null;
        }

        // Prefer published models that fit on at least one standard PC, so the 4 PCs stay useful in the late game.
        List<Pc> pcs = [.. State.Pcs.Where(pc => !pc.IsServer && pc.IsComplete)];
        List<AiModel> pcModels = [.. published.Where(model => pcs.Any(pc => GetFit(GetReleasedParameters(model), pc).Fits))];
        List<AiModel> pool = pcModels.Count > 0 && _random.NextDouble() < 0.85 ? pcModels : published;

        // Avoid duplicating the exact same model when other published models are available.
        List<AiModel> fresh = [.. pool.Where(model => State.Contracts.All(other => other.ModelId != model.Id))];
        AiModel chosen = (fresh.Count > 0 ? fresh : pool)[_random.Next((fresh.Count > 0 ? fresh : pool).Count)];

        double size = GetReleasedParameters(chosen);
        double bestPcTps = pcs.Select(pc => GetTokensPerSecond(size, pc)).DefaultIfEmpty(0).Max();
        double referenceTps = bestPcTps > 0 ? bestPcTps : State.Pcs.Select(pc => GetTokensPerSecond(size, pc)).DefaultIfEmpty(25).Max();

        // Calibrate tok/s demand: 55% to 92% of the best PC's speed, rounded to 5, at least 15 tok/s.
        double difficulty = 0.55 + _random.NextDouble() * 0.37;
        double minTps = Math.Clamp(Math.Round(referenceTps * difficulty / 5) * 5, 15, 250);
        double duration = ContractDurations[_random.Next(ContractDurations.Length)];

        // Payout scales with the model's standalone market value, duration, and speed demand.
        double baseValue = GetStandaloneMarketValue(chosen);
        double rateFactor = 0.45 + 0.35 * ((difficulty - 0.55) / 0.37);
        double rawPayout = Math.Max(150, baseValue * duration * rateFactor);
        double payout = PartCatalog.RoundPrice(rawPayout);

        (string Company, string Task, string Kind)[] matching =
            [.. ContractTemplates.Where(template => template.Kind == chosen.Kind)];
        (string company, string task, _) = matching.Length > 0
            ? matching[_random.Next(matching.Length)]
            : ContractTemplates[_random.Next(ContractTemplates.Length)];

        return new HostingContract
        {
            Id = NextId(),
            Company = company,
            Task = task,
            ModelId = chosen.Id,
            MinTokensPerSecond = minTps,
            Duration = duration,
            Payout = payout,
            ExpiresIn = ContractOfferLifetime,
        };
    }
}
