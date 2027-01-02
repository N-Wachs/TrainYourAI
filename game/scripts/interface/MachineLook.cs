using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Everything that shows machines in the same way on several pages: colours, badges and progress.</summary>
public static class MachineLook
{
    public const float FactHeight = 69;
    public const float FactSpace = 10;

    private const int BadgeSize = 16;

    /// <summary>For the end of every switch: a new job shall be noticed there instead of looking like one of the others.</summary>
    public static Exception CreateUnknownJob(MachineJobType job) => new InvalidOperationException($"The interface does not know the job {job}");

    public static Color GetJobColor(MachineJobType job) => job switch
    {
        MachineJobType.Free => UiStyle.Good,
        MachineJobType.Training => UiStyle.Accent,
        MachineJobType.Rsi => UiStyle.Gold,
        MachineJobType.TokenSearch => UiStyle.Teal,
        MachineJobType.TokenOptimize => UiStyle.Violet,
        MachineJobType.Contract => UiStyle.Orange,
        _ => throw CreateUnknownJob(job),
    };

    /// <summary>Soft for machines that do not run.</summary>
    public static Color GetStatusColor(Rules game, Pc pc) => game.IsRunning(pc) ? GetJobColor(pc.Job.Type) : UiStyle.SoftText;

    public static Color GetFitColor(ModelFit fit) => !fit.Fits ? UiStyle.Bad : fit.NeedsRam ? UiStyle.Gold : UiStyle.Good;

    public static float GetBadgeWidth(Rules game, Pc pc) => Ui.Measure(MachineTexts.GetStatus(game, pc), BadgeSize, 600) + 24;

    /// <summary>A small coloured field with the status of the machine.</summary>
    public static void AddBadge(Control parent, Rules game, Pc pc, float x, float y) =>
        Ui.AddBadge(parent, MachineTexts.GetStatus(game, pc), x, y, GetBadgeWidth(game, pc), 27, BadgeSize, GetStatusColor(game, pc), 0.15f);

    /// <summary>The line that says whether a model fits.</summary>
    public static Label AddFit(Control parent, float x, float y, float width) => Ui.AddText(parent, "", x, y, width, 18, null, 600);

    public static void ShowFit(Label label, Rules game, double parameters, Pc pc) =>
        Ui.Show(label, MachineTexts.GetFit(game, parameters, pc), GetFitColor(game.GetFit(parameters, pc)));

    /// <summary>A dark field with a name and a value. Returns the value.</summary>
    public static Label AddFact(Control parent, float x, float y, float width, string name, string tip = "", string value = "")
    {
        Panel field = Ui.AddPanel(parent, x, y, width, FactHeight, UiStyle.Field, 12);
        if (tip.Length > 0)
        {
            Ui.AddTipText(field, name, tip, 14, 9);
        }
        else
        {
            Ui.AddText(field, name, 14, 9, width - 24, 16, UiStyle.SoftText);
        }

        return Ui.AddText(field, value, 14, 32, width - 24, 20, null, 600);
    }

    /// <summary>Three facts next to each other over the whole width. Returns their values.</summary>
    /// <param name="secondTip">Explains the one in the middle.</param>
    public static (Label First, Label Second, Label Third) AddFacts(
        Control parent, float y, float width, string first, string second, string third, string secondTip = "")
    {
        float factWidth = GetFactWidth(width);
        float step = factWidth + FactSpace;
        return (AddFact(parent, 0, y, factWidth, first), AddFact(parent, step, y, factWidth, second, secondTip), AddFact(parent, 2 * step, y, factWidth, third));
    }

    /// <summary>The width of one of three facts.</summary>
    public static float GetFactWidth(float width) => (width - 2 * FactSpace) / 3;

    /// <summary>"Everything Ever Written + 2"</summary>
    public static string GetTexts(Rules game, Tokenizer tokenizer) => TokenizerPage.GetDatasetNames(game, tokenizer);

    /// <summary>"1,420 of 2,000 slots (812 tokens)"</summary>
    public static string GetTokenCount(Rules game, Tokenizer tokenizer) =>
        FormattableString.Invariant($"{game.GetUsedSlots(tokenizer):N0} of {game.TokenLimit:N0} slots ({tokenizer.Tokens.Count:N0} tokens)");

    /// <summary>Tokens that are never used any more, a full tokenizer replaces them first.</summary>
    public static int CountUseless(Rules game, Tokenizer tokenizer) => game.GetTokenShares(tokenizer).Count(token => token.Value <= 0);

    /// <summary>The bar below a job, 0 to 1: how far the current step is, for a training the AI Index.</summary>
    public static double GetJobShare(Rules game, Pc pc) => pc.Job.Type switch
    {
        MachineJobType.Free => 0,
        MachineJobType.Training => (game.State.Run?.LastTest?.Index ?? 0) / 100,
        MachineJobType.Rsi => GetRsiShare(game, pc),
        MachineJobType.TokenSearch => GetSearchShare(game, pc),
        MachineJobType.TokenOptimize => GetOptimizeShare(game, pc),
        MachineJobType.Contract => GetContractShare(pc),
        _ => throw CreateUnknownJob(pc.Job.Type),
    };

    /// <summary>How much of the answers RSI has read, 0 to 1. It can only start when the trained model has written all of them.</summary>
    public static double GetRsiShare(Rules game, Pc pc)
    {
        if (!game.IsRsiRating || game.State.Run is not { IsTesting: false, Task: { IsWritten: true } task } run || game.GetJobModel(pc) is not { } model)
        {
            return 0;
        }

        return Math.Min(1, run.HelperReading / game.GetRsiReadingSeconds(model, pc, task));
    }

    private static double GetSearchShare(Rules game, Pc pc) =>
        game.GetJobModel(pc) is { } model ? pc.Job.Seconds / game.GetTokenSearchSeconds(model, pc) : 0;

    private static double GetOptimizeShare(Rules game, Pc pc) =>
        Math.Clamp(pc.Job.Seconds / Math.Max(1, game.GetTokenOptimizeSeconds(pc)), 0, 1);

    public static double GetContractShare(Pc pc) =>
        pc.Job.ContractDuration > 0 ? Math.Clamp(pc.Job.ContractElapsed / pc.Job.ContractDuration, 0, 1) : 0;

    /// <summary>The kinds of the texts the player owns, and those that are already used by a training or a job.</summary>
    public static List<ModelKind> GetKnownKinds(Rules game, IEnumerable<string> focusIds)
    {
        HashSet<string> used = [.. game.State.DatasetIds.Select(id => game.Data.GetDataset(id).Kind), GameData.GeneralKind];
        if (game.State.Run is { } run)
        {
            used.Add(run.Kind);
        }

        string[] chosen = [.. focusIds];
        return [.. game.Data.Balance.Kinds.Where(kind => used.Contains(kind.Id) || kind.Focuses.Exists(chosen.Contains))];
    }

    /// <summary>What belongs to a kind. General has everything that no specialist has for itself.</summary>
    public static List<Focus> GetFocuses(Rules game, ModelKind kind)
    {
        if (kind.Focuses.Count > 0)
        {
            return kind.Focuses.ConvertAll(game.Data.GetFocus);
        }

        HashSet<string> special = [.. game.Data.Balance.Kinds.SelectMany(other => other.Focuses)];
        return game.Data.Balance.Focuses.FindAll(focus => !special.Contains(focus.Id));
    }
}
