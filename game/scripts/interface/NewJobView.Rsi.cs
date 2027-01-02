using Godot;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>RSI: what the model may practise and when it tests and stops.</summary>
public partial class NewJobView
{
    private void BuildRsi(Section section, float y)
    {
        Label reads = Ui.AddText(section, "", 0, y, _width, 16, UiStyle.SoftText);
        var goals = new RsiGoalChoice(_host, _width, () => _choice.TestEvery, () => _choice.TargetIndex, (testEvery, targetIndex) =>
        {
            _choice.TestEvery = testEvery ?? _choice.TestEvery;
            _choice.TargetIndex = targetIndex ?? _choice.TargetIndex;
            if (targetIndex > 0 && _choice.TestEvery == 0)
            {
                _choice.TestEvery = Rules.TestEveryForTarget;
            }

            return true;
        }) { Position = new Vector2(0, y + 28) };
        _goals = goals;
        section.AddChild(goals);
        var focuses = new FocusChoice(_host, _width, () => _choice.FocusIds, chosen =>
        {
            _choice.FocusIds = chosen;
            return true;
        }) { Position = new Vector2(0, y + 28 + RsiGoalChoice.ControlHeight + 14) };
        section.AddChild(focuses);
        Label warning = Ui.AddText(section, "", 0, WarningY, _width, 16, UiStyle.Gold);
        section.Track(() =>
        {
            goals.Refresh();
            focuses.Refresh();
            Ui.Show(warning, GetWarning());
            AiModel? model = ChosenModel;
            Ui.Show(reads, model != null ? $"{model.Name} reads {MachineTexts.GetReading(Game, model, _pc)}" : "");
        });
    }
}
