using Godot;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>Buttons to choose one of the finished models. With many models the arrows show the others.</summary>
public static class ModelTabs
{
    private const int TextSize = 17;
    private const float Height = 40;
    private const float Space = 6;

    /// <param name="first">The first shown model, changed by the arrows.</param>
    public static void Build(Control parent, float x, float y, float width, IReadOnlyList<AiModel> models, AiModel? selected, int first, Action<AiModel> choose, Action<int> scroll)
    {
        float[] widths = [.. models.Select(model => Ui.GetButtonWidth(GetName(model), TextSize))];
        bool hasArrows = widths.Sum() + Space * (models.Count - 1) > width;
        float left = x + (hasArrows ? Height + Space : 0);
        float end = x + width - (hasArrows ? Height + Space : 0);
        first = hasArrows ? Math.Clamp(first, 0, models.Count - 1) : 0;
        int next = first;
        for (; next < models.Count && left + widths[next] <= end; next++)
        {
            AiModel model = models[next];
            UiButton button = Ui.AddButton(parent, GetName(model), left, y, widths[next], Height, () => choose(model), ButtonLook.Normal, TextSize, place: GetPlaceName(model));
            button.SetSelected(model == selected);
            left += widths[next] + Space;
        }

        if (hasArrows)
        {
            Ui.AddButton(parent, "<", x, y, Height, Height, () => scroll(Math.Max(0, first - 3))).Disabled = first == 0;
            Ui.AddButton(parent, ">", x + width - Height, y, Height, Height, () => scroll(Math.Min(models.Count - 1, first + 3))).Disabled = next >= models.Count;
        }
    }

    /// <summary>For <see cref="InterfacePage.Selection"/>.</summary>
    public static string GetPlaceName(AiModel? model) => $"model:{model?.Id}";

    private static string GetName(AiModel model) => $"{model.Name}, {MachineTexts.Parameters(model.Parameters)}";
}
