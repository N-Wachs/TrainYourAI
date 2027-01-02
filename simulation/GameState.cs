using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>What one kind of model earns on the market. The newest release replaces the one before.</summary>
public sealed class Release
{
    public int ModelId { get; set; }

    public string ModelName { get; set; } = "";

    public double Parameters { get; set; }

    /// <summary>Quality of the model before quantizing, needed to judge the next one.</summary>
    public double ModelQuality { get; set; }

    /// <summary>Quality after quantizing.</summary>
    public double Quality { get; set; }

    public double Buyers { get; set; }

    /// <summary>Income per second on the first day.</summary>
    public double StartValue { get; set; }

    public double Age { get; set; }
}

public sealed class Trend
{
    public string Kind { get; set; } = "";

    public double SecondsLeft { get; set; }
}

/// <summary>A company request to host one of the player's published models for a fixed duration.</summary>
public sealed class HostingContract
{
    public int Id { get; set; }

    public string Company { get; set; } = "";

    public string Task { get; set; } = "";

    public int ModelId { get; set; }

    public double MinTokensPerSecond { get; set; }

    public double Duration { get; set; }

    public double Payout { get; set; }

    public double ExpiresIn { get; set; }
}

/// <summary>Everything that is saved. Only changed by <see cref="Game"/>.</summary>
public sealed class GameState
{
    /// <summary>Saves of version 1 had no jobs for machines and cannot be continued.</summary>
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    public double Money { get; set; }

    public double PlaySeconds { get; set; }

    /// <summary>The biggest model that was properly trained. New hardware, places and datasets depend on it.</summary>
    public double BestParameters { get; set; }

    /// <summary>Index in the list of garages.</summary>
    public int GarageLevel { get; set; }

    public int FuseLevel { get; set; }

    public int CoolingLevel { get; set; }

    public bool IsFuseTripped { get; set; }

    public List<Pc> Pcs { get; set; } = [];

    public List<Order> Orders { get; set; } = [];

    /// <summary>Lies in the package at the hatch.</summary>
    public List<PartId> Package { get; set; } = [];

    /// <summary>Unpacked parts, ready to be installed.</summary>
    public List<PartId> Inventory { get; set; } = [];

    public List<string> DatasetIds { get; set; } = [];

    public List<Tokenizer> Tokenizers { get; set; } = [];

    public List<AiModel> Models { get; set; } = [];

    public Dictionary<string, Release> Releases { get; set; } = [];

    public TrainingRun? Run { get; set; }

    /// <summary>Finished, but the player has not decided yet whether to keep it.</summary>
    public AiModel? FinishedModel { get; set; }

    public Trend? Trend { get; set; }

    public double SecondsToTrend { get; set; } = 200;

    /// <summary>Open company hosting contracts, unlocked from Garage 2 on.</summary>
    public List<HostingContract> Contracts { get; set; } = [];

    public double SecondsToContract { get; set; } = 15;

    public int LastId { get; set; }

    /// <summary>Number of models made so far, for their names.</summary>
    public Dictionary<string, int> ModelNumbers { get; set; } = [];
}

public enum GameEventType
{
    PackageArrived,
    DownloadFinished,
    UpgradeInstalled,
    FuseTripped,
    Rated,
    TestFinished,
    TrainingFinished,
    Released,
    TrendStarted,
    NewStage,
    Purchase,
    TokenCompleted,
    /// <summary>A model has found a token by itself. The text is the token.</summary>
    TokenFound,
    /// <summary>The player has moved into a bigger garage. The text is its name, the value its level.</summary>
    GarageMoved,
    /// <summary>RSI paused because a test reached the target index. The value is the reached index.</summary>
    RsiGoalReached,
    /// <summary>A new company hosting contract is available.</summary>
    ContractArrived,
    /// <summary>A hosted company contract finished and paid out.</summary>
    ContractCompleted,
    /// <summary>A tokenizer used more slots than allowed and has lost its weakest tokens. The text is its name, the value their number.</summary>
    TokensTrimmed,
}

/// <summary>Something that happened, for messages, sounds and light.</summary>
public sealed record GameEvent(GameEventType Type, string Text, double Value = 0);
