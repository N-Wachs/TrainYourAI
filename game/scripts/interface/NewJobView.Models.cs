using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>The choice of a finished model, for the jobs that need one.</summary>
public partial class NewJobView
{
    private const double TargetFastSpeed = 100;

    private bool IsRsi => SelectedType == MachineJobType.Rsi;

    private AiModel? ChosenModel => _choice.PreferSpeed ? PickSpeedModel() : PickQualityModel();

    private List<AiModel> GetFittingModels() => [.. Game.State.Models.Where(model => Game.GetFit(model.Parameters, _pc).Fits)];

    /// <summary>Largest fitting model on this machine with the highest quality/accuracy.</summary>
    private AiModel? PickQualityModel() => GetFittingModels()
        .OrderByDescending(model => IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model))
        .ThenByDescending(model => model.Parameters)
        .ThenByDescending(model => Game.GetTokensPerSecond(model.Parameters, _pc))
        .FirstOrDefault();

    /// <summary>Fast fitting model targeting ~100 tok/s (best model that still reaches 100 tok/s, or fastest fitting).</summary>
    private AiModel? PickSpeedModel()
    {
        List<AiModel> fitting = GetFittingModels();
        if (fitting.Count == 0)
        {
            return null;
        }

        List<AiModel> fastEnough = [.. fitting.Where(model => Game.GetTokensPerSecond(model.Parameters, _pc) >= TargetFastSpeed)];
        if (fastEnough.Count > 0)
        {
            return fastEnough
                .OrderByDescending(model => IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model))
                .ThenByDescending(model => model.Parameters)
                .First();
        }

        return fitting
            .OrderByDescending(model => Game.GetTokensPerSecond(model.Parameters, _pc))
            .ThenByDescending(model => model.Parameters)
            .First();
    }

    /// <summary>The same for every job that needs a model: choose it, then what belongs to the job, then the button.</summary>
    /// <param name="getProblem">Short, because it stands on the button. Null if the job can start.</param>
    private void BuildModelJob(Section section, float y, Action<Section, float> buildJob, string startText, Func<AiModel, string?> getProblem)
    {
        if (Game.State.Models.Count == 0)
        {
            BuildNoModel(section, y);
            return;
        }

        buildJob(section, BuildModelPresets(section, y));
        UiButton start = Ui.AddButton(section, "", 0, ButtonY, _width, 54, Start, ButtonLook.Main, 20);
        section.Track(() =>
        {
            string? problem = ChosenModel is { } model ? getProblem(model) : "No model fits";
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? startText);
        });
    }

    private void BuildNoModel(Section section, float y)
    {
        float midY = y + 140;
        Ui.AddText(section, "No finished model yet", 0, midY, _width, 22, null, 600, HorizontalAlignment.Center);
        Ui.AddParagraph(section, "Finish your first training to use RSI or model-based token search. You can already run the CPU Optimize job right now.",
            40, midY + 38, _width - 80, 17).HorizontalAlignment = HorizontalAlignment.Center;
        Ui.AddButton(section, "Go to Training", (_width - 170) / 2, midY + 116, 170, 44, () => _host.OpenPage(InterfacePageId.Training), ButtonLook.Main);
    }

    /// <summary>Two side-by-side model presets: Max Quality vs Fast (~100 tok/s).</summary>
    private float BuildModelPresets(Section section, float y)
    {
        AiModel? qualityModel = PickQualityModel();
        AiModel? speedModel = PickSpeedModel();
        if (qualityModel == null || speedModel == null)
        {
            Panel empty = Ui.AddField(section, 0, y, _width, 118);
            Ui.AddText(empty, $"No finished model fits on {Game.GetMachineName(_pc)}", 18, 28, _width - 36, 19, UiStyle.Bad, 600, HorizontalAlignment.Center);
            Ui.AddText(empty, "Upgrade VRAM/RAM, or use the CPU Optimize job instead.", 18, 62, _width - 36, 16, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            return y + 132;
        }

        const float gap = 12;
        const float cardHeight = 132;
        float cardWidth = (_width - gap) / 2;
        Color accent = MachineLook.GetJobColor(SelectedType);

        BuildPresetCard(section, 0, y, cardWidth, cardHeight, false, "Max Quality", "Largest fitting, highest quality", qualityModel, accent);
        BuildPresetCard(section, cardWidth + gap, y, cardWidth, cardHeight, true, "Fast (~100 tok/s)", "Speed over quality", speedModel, accent);
        return y + cardHeight + 14;
    }

    private void BuildPresetCard(
        Section section, float x, float y, float width, float height, bool isSpeed,
        string title, string subtitle, AiModel model, Color accent)
    {
        UiButton card = Ui.AddButton(section, "", x, y, width, height, () => _choice.PreferSpeed = isSpeed, ButtonLook.FieldCard, place: JobChoice.GetPresetName(isSpeed));
        card.AccentColor = accent;

        Ui.AddText(card, title, 16, 12, width - 32, 19, null, 600);
        Ui.AddText(card, subtitle, 16, 36, width - 32, 14, UiStyle.SoftText);

        Ui.AddDot(card, 16, 68, 10, UiStyle.GetKindColor(model.Kind));
        Ui.AddText(card, model.Name, 34, 63, width - 126, 17, null, 600);
        Ui.AddText(card, MachineTexts.Parameters(model.Parameters), width - 92, 63, 76, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        Label statLeft = Ui.AddText(card, "", 16, 95, (width - 32) / 2 + 12, 16, accent, 600);
        Label statRight = Ui.AddText(card, "", width / 2, 95, width / 2 - 16, 16, UiStyle.SoftText, 600, HorizontalAlignment.Right);

        section.Track(() =>
        {
            card.SetSelected(_choice.PreferSpeed == isSpeed);
            double metric = IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model);
            double tps = Game.GetTokensPerSecond(model.Parameters, _pc);
            Ui.Show(statLeft, IsRsi ? $"{Ui.Percent(metric)} accuracy" : $"{Ui.Percent(metric)} quality");
            Ui.Show(statRight, $"{Ui.Rate(tps)} tok/s", tps >= TargetFastSpeed ? UiStyle.Good : UiStyle.SoftText);
        });
    }
}
