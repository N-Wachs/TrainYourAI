using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>Names and values of the offers in the shop.</summary>
public static class ShopTexts
{
    private static readonly Dictionary<string, string> PluralNames = new()
    {
        [PartKinds.Case] = "Cases", [PartKinds.Board] = "Motherboards", [PartKinds.Cpu] = "CPUs", [PartKinds.Cooler] = "CPU coolers",
        [PartKinds.Ram] = "RAM", [PartKinds.Ssd] = "SSDs", [PartKinds.Psu] = "Power supplies", [PartKinds.Gpu] = "GPUs",
    };

    public static string GetPluralName(PartKind kind, string form) => form == PartForms.Server ? kind.Name + "s" : PluralNames[kind.Id];

    /// <summary>"GPU module" in the middle of a sentence stays, "Memory module" becomes "memory module".</summary>
    public static string GetNameInSentence(PartKind kind) =>
        kind.Id == PartKinds.Gpu ? kind.Name : char.ToLowerInvariant(kind.Name[0]) + kind.Name[1..];

    /// <summary>$4,800 without cents.</summary>
    public static string GetPrice(double price) => NumberTexts.Money(price).Replace(".00", "", StringComparison.Ordinal);

    /// <summary>In full up to 99,999 W, then "150 kW", "2.4 MW", so endless levels still fit.</summary>
    public static string GetWatts(double watts)
    {
        if (watts < 100_000)
        {
            return Ui.Watts(watts);
        }

        string[] units = ["W", "kW", "MW", "GW", "TW", "PW"];
        int unit = 0;
        while (watts >= 1000 && unit < units.Length - 1)
        {
            watts /= 1000;
            unit++;
        }

        return $"{Ui.Number(watts, watts >= 100 ? "0" : "0.#")} {units[unit]}";
    }

    public static string GetUnlock(double parameters) => $"First train a model with {NumberTexts.Parameters(Math.Ceiling(parameters))}";

    /// <summary>The values of a part. If it replaces an old one, "old → new" wherever something changes.</summary>
    public static List<(string Name, string Value)> GetEffects(PartInfo part, PartInfo? old)
    {
        var effects = new List<(string, string)>();
        void Add(string name, Func<PartInfo, string> format)
        {
            string value = format(part);
            effects.Add((name, old != null && format(old) != value ? $"{format(old)} \u2192 {value}" : value));
        }

        switch (part.Id.Kind)
        {
            case PartKinds.Case:
                Add("Room for", info => $"{info.Fits} GPUs");
                Add("Less heat", info => $"{info.Cools:0} %");
                break;
            case PartKinds.Board:
                Add("GPU slots", info => info.Slots.ToString());
                Add("Speed", info => Ui.Percent(info.Speed));
                break;
            case PartKinds.Cpu:
                Add("Finds matches", info => $"{info.Search}x");
                Add("Answers", info => $"+{info.Answers:0} %");
                break;
            case PartKinds.Cooler:
                Add("Less heat", info => $"{info.Cools:0} %");
                break;
            case PartKinds.Gpu:
                Add("VRAM", info => NumberTexts.Memory(info.Memory));
                Add("Speed", info => Ui.Percent(info.Speed));
                break;
            case PartKinds.Ram:
                Add("RAM", info => NumberTexts.Memory(info.Memory));
                Add("Speed", info => Ui.Percent(info.Speed));
                break;
            case PartKinds.Ssd:
                Add("Storage", info => NumberTexts.Memory(info.Memory));
                break;
            case PartKinds.Network:
                Add("Lost per further GPU module", info => GetLoss(info.Loss));
                break;
            case PartKinds.Psu:
                Add("Provides", info => GetWatts(info.Provides));
                break;
        }

        if (part.Watts > 0)
        {
            Add("Power", info => GetWatts(info.Watts));
        }

        return effects;
    }

    /// <summary>What a module adds to its rack, for the picture of the rack. Empty if there is no short value.</summary>
    public static string GetModuleValue(PartInfo module) => module.Id.Kind switch
    {
        PartKinds.Gpu or PartKinds.Ram or PartKinds.Ssd => NumberTexts.Memory(module.Memory),
        PartKinds.Cpu => $"+{module.Answers:0} %",
        PartKinds.Network => module.Loss < 0.005 ? "" : $"-{GetLoss(module.Loss)}",
        _ => "",
    };

    private static string GetLoss(double percent) => $"{Ui.Number(percent, percent < 0.95 ? "0.##" : "0.#")} %";
}
