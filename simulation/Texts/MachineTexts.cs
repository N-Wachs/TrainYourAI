using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Texts;

/// <summary>The only place that makes the texts about machines, so the PC interface and the garage always say the same.</summary>
public static class MachineTexts
{
    /// <summary>"Needs 5.2 GB. PC 2 has 6 GB VRAM. Fits". The RAM is only mentioned when the VRAM is not enough.</summary>
    public static string GetFit(Game game, double parameters, Pc pc)
    {
        ModelFit fit = game.GetFit(parameters, pc);
        string ram = fit.NeedsRam ? $" + {NumberTexts.Memory(fit.Ram)} RAM" : "";
        return $"Needs {NumberTexts.Memory(parameters)}. {game.GetMachineName(pc)} has {NumberTexts.Memory(fit.Vram)} VRAM{ram}. {GetFitResult(fit)}";
    }

    public static string GetFitResult(ModelFit fit) => !fit.Fits ? "Does not fit" : fit.NeedsRam ? "Fits, but slower" : "Fits";

    /// <summary>"Free", "Training: General 5", "RSI: General 4" or "Token search: General 4".</summary>
    public static string GetJob(Game game, Pc pc)
    {
        string model = game.GetJobModel(pc)?.Name ?? "";
        return pc.Job.Type switch
        {
            MachineJobType.Training => $"Training: {GetRunName(game)}",
            MachineJobType.Rsi => $"RSI: {model}",
            MachineJobType.TokenSearch => $"Token search: {model}",
            _ => "Free",
        };
    }

    /// <summary>The name that the model in training gets when it is kept, for example "General 5". Empty without a training.</summary>
    public static string GetRunName(Game game) => game.State.Run is { } run
        ? $"{game.Data.GetModelKind(run.Kind).Name} {game.State.ModelNumbers.GetValueOrDefault(run.Kind) + 1}" : "";

    /// <summary>"3 of 8 parts missing" or "Power unit and GPU module missing". Empty if nothing is missing.</summary>
    public static string GetMissing(Game game, Pc pc)
    {
        if (pc.IsComplete)
        {
            return "";
        }

        List<string> names = [.. pc.MissingKinds.Select(kind => game.Data.GetKind(kind, pc.Form).Name)];
        if (!pc.IsServer)
        {
            return names.Count == PartKinds.All.Count() ? "no case yet, order one in the shop" : $"{names.Count} of {PartKinds.All.Count()} parts missing";
        }

        return (names.Count == 1 ? names[0] : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}") + " missing";
    }

    /// <summary>The line for looking at a machine: "PC 2 - VRAM 6 GB, RAM 4 GB - RSI: General 4".</summary>
    public static string GetLine(Game game, Pc pc)
    {
        if (!pc.IsComplete)
        {
            return $"{game.GetMachineName(pc)} - {GetMissing(game, pc)}";
        }

        string memory = $"VRAM {NumberTexts.Memory(game.GetVram([pc]))}, RAM {NumberTexts.Memory(game.GetRam([pc]))}";
        return $"{game.GetMachineName(pc)} - {memory} - {GetState(game, pc)}";
    }

    /// <summary>What the machine does at the moment, also when it is off, incomplete or waits.</summary>
    public static string GetState(Game game, Pc pc)
    {
        if (!pc.IsComplete)
        {
            return GetMissing(game, pc);
        }

        string job = GetJob(game, pc);
        if (!game.IsRunning(pc))
        {
            string off = game.State.IsFuseTripped ? "No power" : "Switched off";
            return pc.Job.Type == MachineJobType.Free ? off : $"{off}, {job} waits";
        }

        bool isPaused = pc.Job.Type == MachineJobType.TokenSearch
            && game.State.Tokenizers.Find(tokenizer => tokenizer.Id == pc.Job.TokenizerId) is { } tokenizer && game.IsTokenSearchPaused(tokenizer);
        return isPaused ? $"{job}, paused, the tokenizer is full" : job;
    }
}
