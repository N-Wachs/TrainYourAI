using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>RSI: a finished model rates the answers instead of the player. Starting and stopping is in Game.Machines.cs.</summary>
public sealed partial class Game
{
    /// <summary>A target index needs tests. This is used when the player has not chosen how often.</summary>
    public const int TestEveryForTarget = 10;

    private const double ShortestReading = 0.2;
    private const double LongestReading = 40;

    /// <summary>True when the latest finished test reached the RSI target index.</summary>
    public bool IsRsiGoalReached => State.Run is { LastTest: { } test } && RsiMachine is { Job.TargetIndex: > 0 } pc
        && test.Index >= pc.Job.TargetIndex;

    /// <summary>True while a model rates. The player can still rate, whoever is first counts.</summary>
    public bool IsRsiRating => State.Run is { } run && RsiMachine is { } pc && GetJobModel(pc) is { } model
        && GetMachineProblem(pc, model.Parameters) == null && GetRsiFocuses(run, pc.Job).Count > 0 && !IsRsiGoalReached;

    /// <summary>What RSI may practise with this model. Chosen focuses that the model does not have are skipped.</summary>
    public IReadOnlyList<Focus> GetRsiFocuses(TrainingRun run, MachineJob job) =>
        [.. GetFocuses(run).Where(focus => job.FocusIds.Count == 0 || job.FocusIds.Contains(focus.Id))];

    /// <summary>How often a helper finds the best answer.</summary>
    public double GetHelperAccuracy(AiModel model)
    {
        double size = State.Run == null ? 1 : Math.Clamp(1 + 0.15 * Math.Log10(model.Parameters / State.Run.Parameters), 0.6, 1.1);
        return Math.Clamp((0.3 + 0.6 * model.Quality) * size, 0.2, 0.95);
    }

    /// <summary>
    /// How long the model reads the prompt and all answers before it decides, with its own tokens and on its own machine.
    /// Reading is much faster than writing. A small model on a strong machine hardly needs any time.
    /// </summary>
    public double GetRsiReadingSeconds(AiModel model, Pc pc, RatingTask task) =>
        GetRsiReadingSeconds(model, pc, task.Prompt.Length + task.Answers.Sum(answer => answer.Text.Length));

    /// <param name="letters">Prompt and answers together, a usual task has about 1,100.</param>
    public double GetRsiReadingSeconds(AiModel model, Pc pc, double letters = 1100)
    {
        const double readingFactor = 6;
        double lettersPerSecond = GetTokensPerSecond(model.Parameters, pc) * Math.Max(1, model.LettersPerToken) * readingFactor;
        return lettersPerSecond <= 0 ? LongestReading : Math.Clamp(letters / lettersPerSecond, ShortestReading, LongestReading);
    }

    private void StepRsi(TrainingRun run, double seconds)
    {
        if (!IsRsiRating || RsiMachine is not { } pc || GetJobModel(pc) is not { } helper)
        {
            return;
        }

        IReadOnlyList<Focus> focuses = GetRsiFocuses(run, pc.Job);
        if (run.Task == null && pc.Job.TestEvery > 0 && run.RatingCount > 0
            && run.RatingCount - (run.LastTest?.RatingCount ?? 0) >= pc.Job.TestEvery)
        {
            StartTest();
            return;
        }

        if (run.FocusId != null && focuses.All(focus => focus.Id != run.FocusId))
        {
            // The player has left something open that this model shall not practise.
            run.Turn++;
            run.FocusId = null;
            run.Task = null;
            run.HelperReading = 0;
            run.Suggestions = [];
        }

        if (run.FocusId == null)
        {
            ChooseFocus(focuses.MinBy(focus => run.Skills.GetValueOrDefault(focus.Id))!.Id);
        }
        else if (run.Task == null)
        {
            SendPrompt(0);
        }
        else if (run.Task.IsWritten && (run.HelperReading += seconds) >= GetRsiReadingSeconds(helper, pc, run.Task))
        {
            double accuracy = GetHelperAccuracy(helper);
            double dice = _random.NextDouble();
            FinishTask(dice < accuracy ? 2 : dice < accuracy + (1 - accuracy) * 0.6 ? 1 : 0, run.Task.Type == TaskType.GoodOrBad ? QuickTaskWeight : 1);
        }
    }
}
