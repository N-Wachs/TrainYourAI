using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>A company for which the machine hosts a model.</summary>
public partial class JobView
{
    private void BuildContract(Section section, float y, AiModel model)
    {
        MachineJob job = _pc.Job;
        double size = Game.GetReleasedParameters(model);
        Ui.AddText(section, job.ContractCompany, 0, y + 4, 340, 21, null, 600);
        Ui.AddText(section, job.ContractTask, 346, y + 7, _width - 346, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        Label fit = MachineLook.AddFit(section, 0, y + 40, _width);
        section.Track(() =>
        {
            ModelFit result = Game.GetFit(size, _pc);
            Ui.Show(fit, $"Hosting {model.Name} ({MachineTexts.Memory(size)} quantized) - {MachineTexts.GetFitResult(result)}", MachineLook.GetFitColor(result));
        });
        y += 78;

        Panel field = Ui.AddField(section, 0, y, _width, 92);
        Ui.AddText(field, "Contract in progress", 18, 14, 320, 18, null, 600);
        Label left = Ui.AddText(field, "", _width - 18 - 200, 14, 200, 18, UiStyle.Orange, 600, HorizontalAlignment.Right);
        UiBar bar = Ui.AddBar(field, 18, 48, _width - 36, 10, UiStyle.Orange);
        bar.IsTimer = true;
        Label pct = Ui.AddText(field, "", 18, 64, _width - 36, 15, UiStyle.SoftText);
        y += 106;

        Label speedFact = MachineLook.AddFact(section, 0, y, FactWidth, "Speed / Required");
        Label payoutFact = MachineLook.AddFact(section, FactWidth + Space, y, FactWidth, "Contract payout");
        Label rateFact = MachineLook.AddFact(section, 2 * (FactWidth + Space), y, FactWidth, "Rate equivalent");
        y += MachineLook.FactHeight + 16;

        Panel sla = Ui.AddField(section, 0, y, _width, 108);
        Ui.AddText(sla, "Service level", 18, 14, 200, 18, null, 600);
        Label slaState = Ui.AddText(sla, "", 220, 14, _width - 238, 17, null, 600, HorizontalAlignment.Right);
        Ui.AddParagraph(sla,
            FormattableString.Invariant($"Payout is transferred when the timer completes. Keep garage heat under control so {Game.GetMachineName(_pc)} stays above {job.ContractMinTps:0} tok/s."),
            18, 46, _width - 36, 16);

        section.Track(() =>
        {
            double remaining = Math.Max(0, job.ContractDuration - job.ContractElapsed);
            double share = MachineLook.GetContractShare(_pc);
            double tps = Game.GetContractTokensPerSecond(model, _pc);
            bool ok = Game.IsRunning(_pc) && tps + 0.01 >= job.ContractMinTps;
            Ui.Show(left, $"{MachineTexts.Duration(remaining)} left");
            bar.Value = share;
            Ui.Show(pct, FormattableString.Invariant($"{share * 100:0} % complete - {Game.GetMachineName(_pc)} is reserved until finished."));
            Ui.Show(speedFact, FormattableString.Invariant($"{tps:0} / {job.ContractMinTps:0} tok/s"), ok ? UiStyle.Good : UiStyle.Bad);
            Ui.Show(payoutFact, MachineTexts.Price(job.ContractPayout), UiStyle.Good);
            Ui.Show(rateFact, $"+{NumberTexts.Money(job.ContractPayout / Math.Max(1, job.ContractDuration))} /s");
            Ui.Show(slaState, !Game.IsRunning(_pc) ? "Paused (no power / off)" : ok ? "Meeting speed target" : "Below target (paused)", ok ? UiStyle.Good : UiStyle.Bad);
        });

        float half = (_width - 12) / 2;
        Ui.AddButton(section, "All contracts", 0, ButtonY, half, ButtonHeight, _host.OpenContracts);
        UiButton cancel = Ui.AddButton(section, "Cancel contract", half + 12, ButtonY, half, ButtonHeight, () => Game.StopJob(_pc));
        cancel.ConfirmText = "Sure? No payout";
    }
}
