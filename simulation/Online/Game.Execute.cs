using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>
/// The host carries out what the guests want to do. Nothing in a command can be trusted: it can come too late, and somebody could
/// send anything. So everything that the interface would never do is refused here, the rest is checked by the usual methods.
/// </summary>
public sealed partial class Game
{
    /// <param name="player">Number of the guest, from 1 on.</param>
    /// <returns>False if it was not possible, then nothing has changed.</returns>
    public bool Execute(GameCommand command, int player) => !IsCopy && command switch
    {
        BuyPart { Part: var part } => IsKnown(part) && Buy(part),
        BuyDataset { Id: var id } => GetOfferedDatasets().Any(dataset => dataset.Id == id) && BuyDataset(id),
        BuyFuse { Level: var level } => level == State.FuseLevel && BuyFuse(),
        BuyCooling { Level: var level } => level == State.CoolingLevel && BuyCooling(),
        BuyPlace { Machines: var machines } => machines == State.Pcs.Count && BuyPlace(),
        BuyGarage { Level: var level } => level == State.GarageLevel && BuyGarage(),
        Unpack _ => State.Package.Count > 0 && Do(Unpack),
        InstallPart install => FindPc(install.Pc) is { } pc && install.Slot >= -1 && FindPart(pc, install.Part.Kind, install.Slot) == install.Old
            && Install(pc, install.Part, install.Slot),
        RemovePart remove => FindPc(remove.Pc) is { } pc && FindPart(pc, remove.Part.Kind, remove.Slot) == remove.Part
            && Remove(pc, remove.Part.Kind, remove.Slot),
        SellPart { Part: var part } => Sell(part),
        SwitchPc change => FindPc(change.Pc) is { } pc && SwitchPc(pc, change.IsOn),
        ResetFuse _ => State.IsFuseTripped && Do(ResetFuse),

        StartRsi start => FindPc(start.Pc) is { } pc && IsFree(pc) && FindModel(start.Model) is { } model && double.IsFinite(start.TargetIndex)
            && start.Focuses.All(id => Balance.Focuses.Any(focus => focus.Id == id))
            && StartRsi(model, pc, start.Focuses, start.TestEvery, start.TargetIndex),
        ChangeRsi change => FindPc(change.Pc) is { } pc && pc.Job.ModelId == change.Model && double.IsFinite(change.TargetIndex ?? 0)
            && (change.Focuses ?? []).All(id => Balance.Focuses.Any(focus => focus.Id == id))
            && ChangeRsi(pc, change.Focuses, change.TestEvery, change.TargetIndex),
        StartTokenSearch start => FindPc(start.Pc) is { } pc && IsFree(pc) && FindModel(start.Model) is { } model && StartTokenSearch(model, pc),
        StartTokenOptimize start => FindPc(start.Pc) is { } pc && IsFree(pc) && StartTokenOptimize(pc),
        StartContract start => FindPc(start.Pc) is { } pc && State.Contracts.Find(contract => contract.Id == start.Contract) is { } contract
            && StartContract(contract, pc),
        StopJob stop => FindPc(stop.Pc) is { } pc && pc.Job.Type == stop.Type && pc.Job.ModelId == stop.Model && pc.Job.ContractId == stop.Contract
            && Do(() => StopJob(pc)),
        SetLayerBits set => FindModel(set.Model) is { } model && set.Layer >= 0 && set.Layer < model.LayerBits.Length && CanRelease(model)
            && Do(() => SetLayerBits(model, set.Layer, set.Bits)),
        ReleaseModel { Model: var id } => FindModel(id) is { } model && ReleaseModel(model),
        DeleteModel { Model: var id } => FindModel(id) is { } model && DeleteModel(model),

        StartTraining start => FindPc(start.Pc) is { } pc && FindTokenizer(start.Tokenizer) is { } tokenizer && double.IsFinite(start.Parameters)
            && start.Mix.All(entry => OwnsDataset(entry.Key) && double.IsFinite(entry.Value) && entry.Value is >= 0 and < 1e6)
            && StartTraining(start.Parameters, start.Mix, tokenizer, pc),
        TurnCommand turn => State.Run is { } run && run.Id == turn.Run && run.Turn == turn.Turn && ExecuteTurn(turn, run),
        StartTest { Run: var id } => State.Run?.Id == id && StartTest(),
        FinishTraining { Run: var id } => State.Run?.Id == id && FinishTraining(),
        KeepModel { Model: var id } => State.FinishedModel?.Id == id && KeepModel() != null,
        DiscardModel { Model: var id } => State.FinishedModel?.Id == id && Do(DiscardFinishedModel),

        CreateTokenizer _ => CreateTokenizer() != null,
        CopyTokenizer { Tokenizer: var id } => FindTokenizer(id) is { } original && CopyTokenizer(original) != null,
        DeleteTokenizer { Tokenizer: var id } => FindTokenizer(id) is { } tokenizer && DeleteTokenizer(tokenizer),
        ToggleDataset toggle => FindTokenizer(toggle.Tokenizer) is { } tokenizer && OwnsDataset(toggle.Dataset)
            && tokenizer.DatasetIds.Contains(toggle.Dataset) != toggle.IsUsed && Do(() => ToggleTokenizerDataset(tokenizer, toggle.Dataset)),
        DeleteToken delete => FindTokenizer(delete.Tokenizer) is { } tokenizer && tokenizer.Tokens.Contains(delete.Token)
            && Do(() => DeleteToken(tokenizer, delete.Token)),

        OpenPage { Tokenizer: var id } => FindTokenizer(id) is { } tokenizer && Do(() => OpenTokenPage(player, tokenizer)),
        ShowNewText show => FindPage(show.Tokenizer) is { } page && page.TextNumber == show.Text && Do(page.ShowNewText),
        CancelToken cancel => FindPage(cancel.Tokenizer) is { } page && page.Target == cancel.Target && Do(page.Cancel),
        ClickPlace click => FindPage(click.Tokenizer) is { } page && page.ClickForGuest(click.Place, click.Target, click.IsHit),
        ChoosePair choose => FindPage(choose.Tokenizer) is { } page && page.ChoosePairForGuest(choose.Place, choose.First, choose.Second, choose.IsPhrase),
        ChooseWord choose => CanMarkWords && FindPage(choose.Tokenizer) is { } page && page.ChooseWordForGuest(choose.Index, choose.Word),
        _ => false,
    };

    /// <summary>
    /// What a guest is told whose command was refused. Null if it is not worth a message: a late click on a prompt, an answer or a
    /// token is normal when several players do the same.
    /// </summary>
    public string? GetRefusal(GameCommand command) => command switch
    {
        BuyPart { Part: var part } => IsKnown(part) && State.Money < Parts.Get(part).Price ? "Not enough money" : null,
        BuyDataset { Id: var id } => GetOfferedDatasets().FirstOrDefault(dataset => dataset.Id == id) is { } wanted && !OwnsDataset(id)
            && State.Money < wanted.Price ? "Not enough money" : null,
        BuyFuse { Level: var level } => GetUpgradeRefusal(level == State.FuseLevel, NextFuse),
        BuyCooling { Level: var level } => GetUpgradeRefusal(level == State.CoolingLevel, NextCooling),
        BuyPlace { Machines: var machines } when machines == State.Pcs.Count => "Not enough money",
        BuyGarage { Level: var level } when level == State.GarageLevel => "Not enough money",
        InstallPart or RemovePart or SellPart => "Somebody else was faster",
        SwitchPc { IsOn: true, Pc: var machine } when OpenMachines.Contains(machine) => "Somebody still works on it",
        StartRsi _ or StartTokenSearch _ or StartTokenOptimize _ or StartContract _ or StartTraining _ => "The machine or the model is not free any more",
        _ => null,
    };

    private string? GetUpgradeRefusal(bool isSameLevel, GarageLevel? next) =>
        isSameLevel && next != null && State.Money < next.Price ? "Not enough money" : null;

    /// <summary>Only for the turn the guest has seen. Every success starts a new turn, except sorting the answers.</summary>
    private bool ExecuteTurn(TurnCommand command, TrainingRun run)
    {
        int turn = run.Turn;
        int placed = run.Task?.Order.Count ?? 0;
        switch (command)
        {
            case ChooseFocus { Focus: var focus }:
                ChooseFocus(focus);
                break;
            case SendPrompt { Index: var index }:
                SendPrompt(index);
                break;
            case RatePick { Index: var index }:
                RatePick(index);
                break;
            case RateOrder { Order: var order } when run.Task is { } task && order.Order().SequenceEqual(Enumerable.Range(0, task.Answers.Count)):
                RateOrder(order);
                break;
            case RateGoodOrBad { IsGood: var isGood }:
                RateGoodOrBad(isGood);
                break;
            case RateMistake { Word: var word }:
                RateMistake(word);
                break;
            case PlaceAnswer place when place.Placed == placed:
                PlaceAnswer(place.Index);
                break;
            case TakeAnswerBack back when back.Placed == placed:
                TakeAnswerBack();
                break;
        }

        return run.Turn != turn || (run.Task?.Order.Count ?? 0) != placed;
    }

    private Pc? FindPc(int index) => index >= 0 && index < State.Pcs.Count ? State.Pcs[index] : null;

    private AiModel? FindModel(int id) => State.Models.Find(model => model.Id == id);

    private Tokenizer? FindTokenizer(int id) => State.Tokenizers.Find(tokenizer => tokenizer.Id == id);

    private TokenPage? FindPage(int tokenizer) => _pages.GetValueOrDefault(tokenizer);

    private bool IsKnown(PartId part) =>
        (part.Form == PartForms.Server ? Balance.ServerParts : part.Form == PartForms.Pc ? Balance.Parts : []).Find(kind => kind.Id == part.Kind) is { } known
        && part.Tier >= 0 && part.Tier <= GetHighestTier(part.Kind, part.Form) && part.Brand >= 0 && part.Brand < known.Brands.Count;

    private static bool Do(Action action)
    {
        action();
        return true;
    }
}
