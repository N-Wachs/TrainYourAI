using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game.Garage;

/// <summary>Short texts about parts for the installation view.</summary>
public static class PartTexts
{
    public static string GetValue(PartInfo part) => part.Id.Kind switch
    {
        PartKinds.Case => $"Room for {part.Fits} GPUs",
        PartKinds.Board => part.Slots == 1 ? "1 GPU slot" : $"{part.Slots} GPU slots",
        PartKinds.Cpu => part.Answers > 0 ? $"+{part.Answers:0} % speed, {part.Watts:0} W" : $"{part.Watts:0} W",
        PartKinds.Cooler => part.Cools > 0 ? $"{part.Cools:0} % less heat" : "Keeps the CPU alive",
        PartKinds.Ram => $"{NumberTexts.Memory(part.Memory)} RAM",
        PartKinds.Gpu => $"{NumberTexts.Memory(part.Memory)} VRAM, {Ui.Watts(part.Watts)}",
        PartKinds.Ssd => $"{NumberTexts.Memory(part.Memory)} storage",
        PartKinds.Network => $"{part.Loss.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} % loss per GPU",
        PartKinds.Psu => $"Up to {Ui.Watts(part.Provides)}",
        _ => throw new ArgumentException($"No text is known for a {part.Id.Kind}"),
    };

    /// <summary>Why the simulation does not allow to take a part out.</summary>
    public static string GetRemoveProblem(Pc pc, string kind) => kind switch
    {
        PartKinds.Case => "Take out all other parts first",
        PartKinds.Board => pc.Gpus.Any(gpu => gpu != null) ? "Take out the GPU first" : "Take out the RAM and the CPU first",
        PartKinds.Cpu => "Take off the cooler first",
        _ => "This part has to stay",
    };
}
