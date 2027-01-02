using System.Globalization;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Texts;

/// <summary>How a part of a text about a machine is meant, the interface chooses a colour for it.</summary>
public enum StateKind
{
    Neutral,
    Good,
    Warning,
    Bad,
}

public readonly record struct StatePiece(string Text, StateKind Kind);

/// <summary>The only place that makes the texts about machines, so the PC interface and the garage always say the same.</summary>
public static class MachineTexts
{
    /// <summary>The short texts of every job.</summary>
    private static readonly Dictionary<MachineJobType, JobTexts> Jobs = new()
    {
        [MachineJobType.Free] = new("Free", "no job", "nothing"),
        [MachineJobType.Training] = new("Training", "training", "the training"),
        [MachineJobType.Rsi] = new("RSI", "RSI", "RSI"),
        [MachineJobType.TokenSearch] = new("Token search", "token search", "a token search"),
        [MachineJobType.TokenOptimize] = new("Optimize", "optimizing", "CPU token optimization"),
        [MachineJobType.Contract] = new("Contract", "hosting", "a hosting contract"),
    };

    // ---------- numbers ----------

    /// <summary>Like <see cref="NumberTexts.Memory"/>, but without zeros at the end: "6 GB", "5.2 GB".</summary>
    public static string Memory(double parameters) => CutZeros(NumberTexts.Memory(parameters));

    /// <summary>Like <see cref="NumberTexts.Parameters"/>, but without zeros at the end: "16M", "379.5B".</summary>
    public static string Parameters(double parameters) => CutZeros(NumberTexts.Parameters(parameters));

    /// <summary>"$250", "$20,000", "$1.5M"</summary>
    public static string Price(double amount) =>
        amount < 1000 ? NumberTexts.Money(amount).Replace(".00", "", StringComparison.Ordinal) : CutZeros(NumberTexts.Money(amount));

    /// <summary>"$12.50 /min", makes contracts of different length comparable.</summary>
    public static string GetContractRate(HostingContract contract) => $"{Price(contract.Payout * 60 / Math.Max(1, contract.Duration))} /min";

    /// <summary>"+4.2 %"</summary>
    /// <param name="gain">0.042 for 4.2 % faster.</param>
    public static string GetSpeedGain(double gain) => string.Create(CultureInfo.InvariantCulture, $"{gain * 100:+0.0;-0.0;0.0} %");

    /// <summary>"1 rating", "4,096 ratings"</summary>
    public static string Count(int count, string name) => $"{count.ToString("N0", CultureInfo.InvariantCulture)} {name}{(count == 1 ? "" : "s")}";

    // ---------- memory ----------

    /// <summary>"Needs 5.2 GB. PC 2 has 6 GB VRAM. Fits". The RAM is only mentioned when the VRAM is not enough.</summary>
    public static string GetFit(Game game, double parameters, Pc pc)
    {
        ModelFit fit = game.GetFit(parameters, pc);
        string ram = fit.NeedsRam ? $" + {Memory(fit.Ram)} RAM" : "";
        return $"Needs {Memory(parameters)}. {game.GetMachineName(pc)} has {Memory(fit.Vram)} VRAM{ram}. {GetFitResult(fit)}";
    }

    public static string GetFitResult(ModelFit fit) => !fit.Fits ? "Does not fit" : fit.NeedsRam ? "Fits, but slower" : "Fits";

    // ---------- jobs ----------

    /// <summary>"Free", "Training: General 5", "RSI: General 4", "Token search: General 4", "Optimize: General" or "Contract: Vektor Logistics".</summary>
    public static string GetJob(Game game, Pc pc)
    {
        string detail = pc.Job.Type switch
        {
            MachineJobType.Free => "",
            MachineJobType.Training => GetRunName(game),
            MachineJobType.TokenOptimize => game.GetOptimizeTokenizer(pc)?.Name ?? "All tokenizers",
            MachineJobType.Contract => pc.Job.ContractCompany,
            MachineJobType.Rsi or MachineJobType.TokenSearch => game.GetJobModel(pc)?.Name ?? "",
            _ => throw MachineJob.CreateUnknown(pc.Job.Type),
        };
        return pc.Job.Type == MachineJobType.Free ? GetJobName(pc) : $"{GetJobName(pc)}: {detail}";
    }

    public static string GetJobName(Pc pc) => GetTexts(pc.Job.Type).Name;

    /// <summary>For a sentence: "the training", "a hosting contract".</summary>
    internal static string GetJobObject(MachineJobType type) => GetTexts(type).Object;

    /// <summary>One or two words: "Free", "RSI", "Switched off", "No power" or "Not complete".</summary>
    public static string GetStatus(Game game, Pc pc) => !pc.IsComplete ? "Not complete" : game.IsRunning(pc) ? GetJobName(pc) : GetOff(game);

    /// <summary>The name that the model in training gets when it is kept, for example "General 5". Empty without a training.</summary>
    public static string GetRunName(Game game) => game.State.Run is { } run
        ? $"{game.Data.GetModelKind(run.Kind).Name} {game.State.ModelNumbers.GetValueOrDefault(run.Kind) + 1}" : "";

    /// <summary>Why a machine cannot get a new job. Empty if it is free.</summary>
    public static string GetBusy(Game game, Pc pc)
    {
        string name = game.GetMachineName(pc);
        if (!pc.IsComplete)
        {
            return $"{name} is not complete. {GetMissing(game, pc)}.";
        }

        if (game.State.IsFuseTripped)
        {
            return $"{name} has no power. Flip the switch at the fuse box.";
        }

        return !pc.IsOn ? $"{name} is switched off. Switch it on in the garage." : pc.Job.Type switch
        {
            MachineJobType.Rsi => $"{name} is busy: RSI with {game.GetJobModel(pc)?.Name}. Stop the job on the Machines page first.",
            MachineJobType.TokenSearch => $"{name} is busy: {game.GetJobModel(pc)?.Name} searches for tokens. Stop the job on the Machines page first.",
            MachineJobType.TokenOptimize => $"{name} is busy: optimizing tokenizers on CPU. Stop the job on the Machines page first.",
            MachineJobType.Contract => $"{name} is busy: hosting {game.GetJobModel(pc)?.Name} for {pc.Job.ContractCompany}.",
            MachineJobType.Training => $"{name} is busy with the training of {GetRunName(game)}.",
            MachineJobType.Free => "",
            _ => throw MachineJob.CreateUnknown(pc.Job.Type),
        };
    }

    /// <summary>For a job on a machine that does not run at the moment.</summary>
    public static string GetWaiting(Game game) => game.State.IsFuseTripped ? "Waits until the power is back" : "Waits until it is switched on";

    /// <summary>What RSI does right now: "Grammar: waits for answers", "Grammar: reads answers", or why it does not work.</summary>
    public static string GetRsiProgress(Game game, Pc pc)
    {
        if (!game.IsRunning(pc))
        {
            return GetWaiting(game);
        }

        if (game.State.Run is not { } run)
        {
            return "Waits for the next training";
        }

        IReadOnlyList<Focus> focuses = game.GetRsiFocuses(run, pc.Job);
        if (focuses.Count == 0)
        {
            return "Waits for a model with its focuses";
        }

        if (game.GetJobProblem(pc) is { } problem)
        {
            return problem;
        }

        Focus focus = focuses.FirstOrDefault(focus => focus.Id == run.FocusId) ?? focuses.MinBy(focus => run.Skills.GetValueOrDefault(focus.Id))!;
        return run.IsTesting ? "Waits for the tests" : $"{focus.Name}: {(run.Task is { IsWritten: true } ? "reads" : "waits for")} answers";
    }

    /// <summary>"20 s at 40 tok/s": how long one attempt of a token search takes, and why.</summary>
    public static string GetAttempt(Game game, AiModel model, Pc pc)
    {
        double speed = game.GetTokensPerSecond(model.Parameters, pc);
        double seconds = game.GetTokenSearchSeconds(speed);
        string time = seconds.ToString(seconds < 0.95 ? "0.##" : seconds < 9.95 ? "0.#" : "0", CultureInfo.InvariantCulture);
        return FormattableString.Invariant($"{time} s at {speed.ToString(speed < 10 ? "0.#" : "0", CultureInfo.InvariantCulture)} tok/s");
    }

    /// <summary>"one set of answers in about 1.6 s"</summary>
    public static string GetReading(Game game, AiModel model, Pc pc)
    {
        double seconds = game.GetRsiReadingSeconds(model, pc);
        return $"one set of answers in about {seconds.ToString(seconds < 9.95 ? "0.#" : "0", CultureInfo.InvariantCulture)} s";
    }

    /// <summary>Why a token search cannot find anything: "the tokenizer is full" or "no useful tokens are left". Null if it can.</summary>
    public static string? GetSearchPause(Game game, Tokenizer tokenizer) =>
        !game.IsTokenSearchPaused(tokenizer) ? null : IsFull(game, tokenizer) ? "the tokenizer is full" : "no useful tokens are left";

    /// <summary>Why automatic token search cannot find anything across all tokenizers. Null if at least one has room.</summary>
    public static string? GetSearchPause(Game game) =>
        !game.IsTokenSearchPaused() ? null
        : game.AreAllTokenizersFull
            ? game.State.Tokenizers.Count == 1 ? "the tokenizer is full" : "all tokenizers are full"
            : "no useful tokens are left";

    /// <summary>Why automatic CPU optimization cannot improve any tokenizer right now. Null if at least one can improve.</summary>
    public static string? GetOptimizePause(Game game) =>
        !game.IsTokenOptimizePaused() ? null
        : game.State.Tokenizers.Count == 1 ? "the tokenizer is optimized" : "all tokenizers are optimized";

    /// <summary>Why the job of a running machine has nothing to do at the moment, like "the tokenizer is full". Null if it goes on.</summary>
    public static string? GetPause(Game game, Pc pc) => pc.Job.Type switch
    {
        MachineJobType.TokenSearch => GetSearchPause(game),
        MachineJobType.TokenOptimize => GetOptimizePause(game),
        MachineJobType.Free or MachineJobType.Training or MachineJobType.Rsi or MachineJobType.Contract => null,
        _ => throw MachineJob.CreateUnknown(pc.Job.Type),
    };

    /// <summary>What the player searches for by hand keeps its required slots.</summary>
    public static bool IsFull(Game game, Tokenizer tokenizer) => game.IsTokenizerFull(tokenizer);

    /// <summary>Where a finished model works: "RSI on PC 1, hosting on PC 3". Empty if it has no job.</summary>
    public static string GetWorkplaces(Game game, AiModel model)
    {
        string text = string.Join(", ", game.State.Pcs.Where(pc => pc.Job.ModelId == model.Id)
            .Select(pc => $"{GetTexts(pc.Job.Type).Work} on {game.GetMachineName(pc)}"));
        return StartSentence(text);
    }

    /// <summary>With a capital letter at the start.</summary>
    internal static string StartSentence(string text) => text.Length == 0 ? "" : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>"4m 18s" or "42s"</summary>
    public static string Duration(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(seconds));
        int minutes = total / 60;
        int rest = total % 60;
        return minutes > 0
            ? FormattableString.Invariant($"{minutes}m {rest:00}s")
            : FormattableString.Invariant($"{rest}s");
    }

    // ---------- parts and places ----------

    /// <summary>"3 of 8 parts missing" or "Power unit, network unit and GPU module missing". Empty if nothing is missing.</summary>
    public static string GetMissing(Game game, Pc pc)
    {
        if (pc.IsComplete)
        {
            return "";
        }

        List<string> names = [.. pc.MissingKinds.Select(kind => game.Data.GetKind(kind, pc.Form).Name)];
        if (!pc.IsServer)
        {
            return $"{names.Count} of {PartKinds.All.Count} parts missing";
        }

        for (int index = 1; index < names.Count; index++)
        {
            // "GPU module" keeps its capital letters.
            names[index] = char.IsUpper(names[index][1]) ? names[index] : char.ToLowerInvariant(names[index][0]) + names[index][1..];
        }

        return (names.Count == 1 ? names[0] : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}") + " missing";
    }

    /// <summary>"From 100K parameters on, for $250", or "Available for $250" if the best model is big enough.</summary>
    public static string GetOffer(Game game, double unlockedFrom, double price) =>
        game.State.BestParameters < unlockedFrom ? $"From {Parameters(unlockedFrom)} parameters on, for {Price(price)}" : $"Available for {Price(price)}";

    /// <summary>"Room for 4 PCs" or "4 PCs and 2 server racks".</summary>
    public static string GetRoom(GarageSize garage) => garage.ServerPlaces == 0
        ? $"Room for {Count(garage.PcPlaces, "PC")}" : $"{Count(garage.PcPlaces, "PC")} and {Count(garage.ServerPlaces, "server rack")}";

    // ---------- looking at a machine ----------

    /// <summary>The line for looking at a machine: "PC 2 - VRAM 6 GB, RAM 4 GB - RSI: General 4".</summary>
    public static string GetLine(Game game, Pc pc)
    {
        if (!pc.IsComplete)
        {
            return $"{game.GetMachineName(pc)} - {GetState(game, pc)}";
        }

        string memory = $"VRAM {Memory(game.GetVram([pc]))}, RAM {Memory(game.GetRam([pc]))}";
        return $"{game.GetMachineName(pc)} - {memory} - {GetState(game, pc)}";
    }

    /// <summary>What the machine does at the moment, also when it is off, incomplete or waits.</summary>
    public static string GetState(Game game, Pc pc) => string.Concat(GetStatePieces(game, pc).Select(piece => piece.Text));

    /// <summary>The text of <see cref="GetState"/> in pieces. What says that the machine is free or does not work has its own kind.</summary>
    public static IReadOnlyList<StatePiece> GetStatePieces(Game game, Pc pc)
    {
        if (!pc.IsComplete)
        {
            return [new(!pc.IsServer && !pc.AllParts.Any() ? "no case yet, order one in the shop" : GetMissing(game, pc), StateKind.Neutral)];
        }

        string job = GetJob(game, pc);
        bool isFree = pc.Job.Type == MachineJobType.Free;
        if (!game.IsRunning(pc))
        {
            var off = new StatePiece(GetOff(game), StateKind.Bad);
            return isFree ? [off] : [off, new($", {job} waits", StateKind.Neutral)];
        }

        return GetPause(game, pc) is { } pause ? [new($"{job}, ", StateKind.Neutral), new($"paused, {pause}", StateKind.Warning)]
            : [new(job, isFree ? StateKind.Good : StateKind.Neutral)];
    }

    private static JobTexts GetTexts(MachineJobType type) =>
        Jobs.TryGetValue(type, out JobTexts? texts) ? texts : throw MachineJob.CreateUnknown(type);

    private static string GetOff(Game game) => game.State.IsFuseTripped ? "No power" : "Switched off";

    private static string CutZeros(string text)
    {
        int point = text.IndexOf('.', StringComparison.Ordinal);
        if (point < 0)
        {
            return text;
        }

        int end = point + 1;
        while (end < text.Length && char.IsDigit(text[end]))
        {
            end++;
        }

        return text[..end].TrimEnd('0').TrimEnd('.') + text[end..];
    }

    /// <param name="Name">The job itself: "Token search".</param>
    /// <param name="Work">What a model does: "hosting" on PC 3.</param>
    /// <param name="Object">What a machine is busy with: "a token search".</param>
    private sealed record JobTexts(string Name, string Work, string Object);
}
