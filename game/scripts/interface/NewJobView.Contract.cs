using Godot;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>The offers of companies.</summary>
public partial class NewJobView
{
    private HostingContract? ChosenContract => Game.State.Contracts.Count == 0
        ? null
        : Game.State.Contracts.Find(contract => contract.Id == _choice.ContractId) ?? Game.State.Contracts[0];

    private void BuildContract(Section section, float y)
    {
        if (!Game.AreContractsUnlocked)
        {
            float midY = y + 140;
            Ui.AddText(section, "Contracts unlock in Garage 2", 0, midY, _width, 22, null, 600, HorizontalAlignment.Center);
            Ui.AddParagraph(section, "Move into the bigger garage to receive hosting contracts from companies for your published models.",
                40, midY + 38, _width - 80, 17).HorizontalAlignment = HorizontalAlignment.Center;
            Ui.AddButton(section, "Open the shop", (_width - 170) / 2, midY + 112, 170, 44, () => _host.OpenShop(ShopPage.GarageCategory), ButtonLook.Main);
            return;
        }

        if (Game.State.Contracts.Count == 0)
        {
            float midY = y + 140;
            bool hasPublished = Game.State.Models.Any(model => model.WasReleased);
            Ui.AddText(section, hasPublished ? "Waiting for new contracts" : "No published models on SSD", 0, midY, _width, 22, null, 600, HorizontalAlignment.Center);
            Ui.AddParagraph(section, hasPublished
                ? "New company requests arrive automatically every minute."
                : "Release a model on the Market and keep it on your SSD so companies can ask you to host it.",
                40, midY + 38, _width - 80, 17).HorizontalAlignment = HorizontalAlignment.Center;
            return;
        }

        Ui.AddText(section, $"Available contracts ({Game.State.Contracts.Count})", 0, y, 300, 18, null, 600);
        Ui.AddText(section, "Published models (quantized size)", _width - 280, y + 3, 280, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        const float cardHeight = 104;
        const float cardStep = 112;
        float listHeight = WarningY - (y + 30) - 8;
        var list = new Section(() => "", rows =>
        {
            for (int index = 0; index < Game.State.Contracts.Count; index++)
            {
                BuildContractRow(rows, Game.State.Contracts[index], index * cardStep, cardHeight);
            }

            rows.CustomMinimumSize = new Vector2(_width, Game.State.Contracts.Count * cardStep - (cardStep - cardHeight));
        });
        Ui.AddScroll(section, 0, y + 30, _width + 14, listHeight, list);
        section.Track(list.Refresh);

        Label warning = Ui.AddText(section, "", 0, WarningY, _width, 16, UiStyle.Gold);
        UiButton start = Ui.AddButton(section, "", 0, ButtonY, _width, 54, Start, ButtonLook.Main, 20);
        section.Track(() =>
        {
            Ui.Show(warning, GetWarning());
            HostingContract? contract = ChosenContract;
            string? problem = contract == null ? "No contract selected" : Game.GetContractProblem(contract, _pc);
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? $"Accept & host for {Math.Round(contract!.Duration / 60):0} min");
        });
    }

    private void BuildContractRow(Section section, HostingContract contract, float y, float height)
    {
        AiModel? model = Game.State.Models.Find(other => other.Id == contract.ModelId);
        if (model == null)
        {
            return;
        }

        UiButton card = Ui.AddButton(section, "", 0, y, _width, height, () => _choice.ContractId = contract.Id, ButtonLook.FieldCard, place: JobChoice.GetContractName(contract.Id));
        card.AccentColor = UiStyle.Orange;
        Ui.AddText(card, contract.Company, 14, 10, 260, 18, null, 600);
        Ui.AddText(card, contract.Task, 14, 33, 350, 15, UiStyle.SoftText);
        Ui.AddText(card, MachineTexts.Price(contract.Payout), _width - 170, 10, 156, 20, UiStyle.Good, 600, HorizontalAlignment.Right);
        Ui.AddText(card, MachineTexts.GetContractRate(contract), _width - 170, 35, 156, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        double size = Game.GetReleasedParameters(model);
        Ui.AddDot(card, 14, 59, 10, UiStyle.GetKindColor(model.Kind));
        Ui.AddText(card, $"{model.Name} ({MachineTexts.Memory(size)})  -  {Math.Round(contract.Duration / 60):0} min  -  Needs {contract.MinTokensPerSecond:0} tok/s",
            32, 54, _width - 46, 15, UiStyle.Text);

        Label fitLabel = Ui.AddText(card, "", 14, 78, 250, 15);
        Label speedLabel = Ui.AddText(card, "", 270, 78, _width - 284, 15, null, 600, HorizontalAlignment.Right);
        section.Track(() =>
        {
            card.SetSelected(contract == ChosenContract);
            ModelFit fit = Game.GetFit(size, _pc);
            Ui.Show(fitLabel, MachineTexts.GetFitResult(fit), MachineLook.GetFitColor(fit));
            if (!fit.Fits)
            {
                Ui.Show(speedLabel, "Insufficient VRAM/RAM", UiStyle.Bad);
            }
            else
            {
                double tps = Game.GetTokensPerSecond(size, _pc);
                bool ok = Rules.IsFastEnough(tps, contract.MinTokensPerSecond);
                Ui.Show(speedLabel, FormattableString.Invariant($"{Game.GetMachineName(_pc)}: {tps:0} tok/s {(ok ? "(OK)" : "(too slow)")}"), ok ? UiStyle.Good : UiStyle.Bad);
            }
        });
    }
}
