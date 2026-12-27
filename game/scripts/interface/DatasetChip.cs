using Godot;
using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Game;

/// <summary>A dataset that can be switched on and off, the dot shows its field.</summary>
public partial class DatasetChip : UiButton
{
    private const int TextSize = 17;

    public DatasetChip(GameData data, Dataset dataset, Action action, bool isUsed)
        : base("", action, isUsed ? ButtonLook.RaisedCard : ButtonLook.FieldCard, TextSize)
    {
        float textWidth = Ui.Measure(dataset.Name, TextSize) + 3;
        Ui.AddDot(this, 14, 13, 11, UiStyle.GetKindColor(dataset.Kind));
        Ui.AddText(this, dataset.Name, 33, 6, textWidth, TextSize, isUsed ? UiStyle.Text : UiStyle.SoftText);
        Size = new Vector2(33 + textWidth + 14, 37);
        SetSelected(isUsed);
    }

    public static string GetKindName(GameData data, Dataset dataset) =>
        dataset.Kind == "general" ? "General texts" : $"Texts for {data.GetModelKind(dataset.Kind).Name} models";
}
