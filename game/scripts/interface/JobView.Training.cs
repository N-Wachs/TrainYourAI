using Godot;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>The machine that trains, everything else about it is on the page of the training.</summary>
public partial class JobView
{
    private void BuildTraining(Section section, float y)
    {
        if (Game.State.Run is not { } run)
        {
            return;
        }

        y = BuildModel(section, y, MachineTexts.GetRunName(Game), $"{MachineTexts.Parameters(run.Parameters)} parameters, {Game.Data.GetModelKind(run.Kind).Name}", run.Parameters);
        Label index = MachineLook.AddFact(section, 0, y, FactWidth, "AI Index");
        Label ratings = MachineLook.AddFact(section, FactWidth + Space, y, FactWidth, "Ratings");
        Label rater = MachineLook.AddFact(section, 2 * (FactWidth + Space), y, FactWidth, "Rated by");
        section.Track(() =>
        {
            Ui.Show(index, run.LastTest is { } test ? Ui.Number(test.Index) : "?");
            Ui.Show(ratings, FormattableString.Invariant($"{run.RatingCount:N0}"));
            Ui.Show(rater, Game.IsRsiRating && Game.RsiMachine is { } pc ? Game.GetJobModel(pc)?.Name ?? "" : "you");
        });
        Ui.AddParagraph(section, "There is one training at a time. This machine is free again when the training is finished.", 0, y + MachineLook.FactHeight + 14, _width, 17);
        Ui.AddButton(section, "Open the training", 0, ButtonY, _width, ButtonHeight, () => _host.OpenPage(InterfacePageId.Training), ButtonLook.Main, 21);
    }
}
