using Godot;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>A finished model that rates answers.</summary>
public partial class JobView
{
    private void BuildRsi(Section section, float y, AiModel model)
    {
        Ui.AddText(section, model.Name, 0, y + 4, _width, 21, null, 600);
        float left = Ui.Measure(model.Name, 21, 600) + 14;
        Ui.AddText(section, $"{MachineTexts.Parameters(model.Parameters)} parameters", left, y + 7, _width - left, 19, UiStyle.SoftText);
        y += 44;

        float factWidth = MachineLook.GetFactWidth(_width);
        Label accuracy = MachineLook.AddFact(section, 0, y, factWidth, "Finds the best answer", NewJobView.AccuracyTip);
        Panel field = Ui.AddPanel(section, factWidth + MachineLook.FactSpace, y, _width - factWidth - MachineLook.FactSpace, MachineLook.FactHeight, UiStyle.Field, 12);
        Label works = Ui.AddText(field, "", 14, 9, field.Size.X - 24, 16, UiStyle.SoftText);
        Label progress = Ui.AddText(field, "", 14, 32, field.Size.X - 24, 20, null, 600);
        y += MachineLook.FactHeight + 11;

        TipLabel reading = Ui.AddTipText(section, "", "", 0, y, 17);
        UiBar bar = Ui.AddBar(section, 0, y + 31, _width, 10, UiStyle.Gold);
        bar.IsTimer = true;
        y += 52;

        var goals = new RsiGoalChoice(_host, _width, () => _pc.Job.TestEvery, () => _pc.Job.TargetIndex,
            (testEvery, targetIndex) => Game.ChangeRsi(_pc, null, testEvery, targetIndex), !Game.IsRunning(_pc))
        {
            Position = new Vector2(0, y),
        };
        section.AddChild(goals);
        y += RsiGoalChoice.ControlHeight + 8;

        var focuses = new FocusChoice(_host, _width, () => _pc.Job.FocusIds,
            chosen => Game.ChangeRsi(_pc, chosen), !Game.IsRunning(_pc)) { Position = new Vector2(0, y) };
        section.AddChild(focuses);
        Ui.AddButton(section, "Stop RSI", 0, ButtonY, _width, ButtonHeight, () => Game.StopJob(_pc), ButtonLook.Normal, 21);
        section.Track(() =>
        {
            Ui.Show(accuracy, Ui.Percent(Game.GetHelperAccuracy(model)));
            Ui.Show(works, Game.State.Run == null ? "No training is running" : $"Works for {MachineTexts.GetRunName(Game)}");
            Ui.Show(progress, MachineTexts.GetRsiProgress(Game, _pc));
            Ui.Show(reading, Game.GetFit(model.Parameters, _pc).Fits ? $"Reads {MachineTexts.GetReading(Game, model, _pc)}" : "");
            reading.Size = new Vector2(Ui.Measure(reading.Text, 17) + 2, reading.Size.Y);
            Ui.SetTip(reading, $"It has {Ui.Rate(Game.GetTokensPerSecond(model.Parameters, _pc))} tokens per second on {Game.GetMachineName(_pc)}. A faster machine or a smaller model reads faster.");
            bar.Value = MachineLook.GetRsiShare(Game, _pc);
            goals.Refresh();
            focuses.Refresh();
        });
    }
}
