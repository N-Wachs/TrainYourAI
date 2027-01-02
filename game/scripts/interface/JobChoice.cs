using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>What the player has chosen for the next job of a machine.</summary>
public sealed class JobChoice
{
    /// <summary>RSI, token search, CPU optimizer or contract, null until chosen.</summary>
    public MachineJobType? Type { get; set; }

    public int ModelId { get; set; }

    /// <summary>False for Max Quality preset, true for Fast (~100 tok/s) preset on RSI and Token search.</summary>
    public bool PreferSpeed { get; set; }

    public int ContractId { get; set; }

    /// <summary>What RSI may practise, empty for everything.</summary>
    public List<string> FocusIds { get; set; } = [];

    /// <summary>RSI: automatically run tests every so many ratings, 0 for off.</summary>
    public int TestEvery { get; set; }

    /// <summary>RSI: pause once a test reaches at least this index, 0 for off.</summary>
    public double TargetIndex { get; set; }

    /// <summary>For <see cref="InterfacePage.Selection"/>, each name with a space in front of it.</summary>
    public string GetPlaceNames() => Type switch
    {
        null => "",
        MachineJobType.Rsi or MachineJobType.TokenSearch => $" {GetPlaceName(Type.Value)} {GetPresetName(PreferSpeed)}",
        MachineJobType.Contract when ContractId != 0 => $" {GetPlaceName(Type.Value)} {GetContractName(ContractId)}",
        MachineJobType.Contract or MachineJobType.TokenOptimize => $" {GetPlaceName(Type.Value)}",
        _ => throw MachineLook.CreateUnknownJob(Type.Value),
    };

    public static string GetPlaceName(MachineJobType type) => $"job:{type}";

    public static string GetPresetName(bool prefersSpeed) => prefersSpeed ? "~preset:fast" : "~preset:quality";

    public static string GetContractName(int id) => $"~contract:{id}";

    /// <summary>Another machine: what fits there is different. The tokenizer stays.</summary>
    public void Reset()
    {
        Type = null;
        ModelId = 0;
        PreferSpeed = false;
        ContractId = 0;
        FocusIds = [];
        TestEvery = 0;
        TargetIndex = 0;
    }
}
