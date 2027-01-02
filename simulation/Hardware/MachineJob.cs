namespace TrainYourAI.Simulation.Hardware;

public enum MachineJobType
{
    Free,
    Training,
    Rsi,
    TokenSearch,
    TokenOptimize,
    Contract,
}

/// <summary>One replacement made by the CPU tokenizer optimizer.</summary>
public sealed record TokenSwap(string Removed, string Added);

/// <summary>What a machine works on. It keeps its job while it is switched off.</summary>
public sealed class MachineJob
{
    public MachineJobType Type { get; set; }

    /// <summary>The finished model that works for RSI, token search or a hosting contract.</summary>
    public int? ModelId { get; set; }

    /// <summary>RSI: what it may practise. Empty means everything.</summary>
    public List<string> FocusIds { get; set; } = [];

    /// <summary>RSI: automatically run tests every so many ratings, 0 for off.</summary>
    public int TestEvery { get; set; }

    /// <summary>RSI: pause once a test reaches at least this index, 0 for off.</summary>
    public double TargetIndex { get; set; }

    /// <summary>Token search / optimizer: the tokenizer currently or last worked on, picked automatically.</summary>
    public int? TokenizerId { get; set; }

    /// <summary>Token search / optimizer: seconds in the current attempt or pass.</summary>
    public double Seconds { get; set; }

    public int Attempts { get; set; }

    public int Found { get; set; }

    /// <summary>Token search / optimizer: the token found last, null before the first one.</summary>
    public string? LastToken { get; set; }

    /// <summary>CPU optimizer: most recent swaps (newest first).</summary>
    public List<TokenSwap> RecentSwaps { get; set; } = [];

    /// <summary>CPU optimizer: how many times faster each tokenizer (by id) got through the swaps of this job, 1.05 for 5 %.</summary>
    public Dictionary<int, double> SpeedGains { get; set; } = [];

    /// <summary>Hosting contract: id of the accepted contract.</summary>
    public int? ContractId { get; set; }

    public string ContractCompany { get; set; } = "";

    public string ContractTask { get; set; } = "";

    public double ContractDuration { get; set; }

    public double ContractElapsed { get; set; }

    public double ContractMinTps { get; set; }

    public double ContractPayout { get; set; }

    /// <summary>For every switch over the types. So a new type is noticed everywhere it was forgotten, instead of counting as another one.</summary>
    internal static ArgumentOutOfRangeException CreateUnknown(MachineJobType type) => new(nameof(type), type, "unknown job of a machine");
}

/// <summary>Whether a model fits into one machine. All values in parameters.</summary>
/// <param name="RamShare">Part of the model that lies in the RAM, 0 to 1.</param>
public readonly record struct ModelFit(double Parameters, double Vram, double Ram, bool Fits, double RamShare)
{
    /// <summary>The RAM is only worth mentioning when the VRAM is not enough.</summary>
    public bool NeedsRam => Parameters > Vram * 1.0001;
}
