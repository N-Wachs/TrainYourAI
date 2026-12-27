using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>RSI: a finished model rates the answers instead of the player.</summary>
public sealed partial class Game
{
    /// <summary>Why a finished model cannot rate for the player, null if it can.</summary>
    public string? GetHelperProblem(AiModel model, int pcIndex)
    {
        if (State.Run is not { } run)
        {
            return "Needs a running training";
        }

        if (RunningPcs.Count < 2)
        {
            return "Needs a second PC";
        }

        Pc pc = State.Pcs[pcIndex];
        if (!RunningPcs.Contains(pc))
        {
            return "This PC is not running";
        }

        if (model.Parameters > GetVram([pc]) + GetRam([pc]))
        {
            return "The model does not fit into this PC";
        }

        Pc[] others = [.. RunningPcs.Where(other => other != pc)];
        return run.Parameters > GetVram(others) + GetRam(others) ? "The training needs this PC" : null;
    }

    public bool StartHelper(AiModel model, int pcIndex)
    {
        if (GetHelperProblem(model, pcIndex) != null)
        {
            return false;
        }

        State.Run!.HelperModelId = model.Id;
        State.Run.HelperPc = pcIndex;
        return true;
    }

    public void StopHelper()
    {
        if (State.Run is { } run)
        {
            run.HelperModelId = null;
            run.HelperPc = null;
        }
    }

    /// <summary>How often a helper finds the best answer.</summary>
    public double GetHelperAccuracy(AiModel model)
    {
        double size = State.Run == null ? 1 : Math.Clamp(1 + 0.15 * Math.Log10(model.Parameters / State.Run.Parameters), 0.6, 1.1);
        return Math.Clamp((0.3 + 0.6 * model.Quality) * size, 0.2, 0.95);
    }

    private void StepHelper(TrainingRun run, double seconds)
    {
        const double readingSeconds = 2.5;
        if (run.HelperModelId is not { } id || State.Models.Find(model => model.Id == id) is not { } helper)
        {
            return;
        }

        if (GetHelperProblem(helper, run.HelperPc!.Value) != null)
        {
            StopHelper();
            return;
        }

        if (run.FocusId == null)
        {
            ChooseFocus(GetFocuses(run).MinBy(focus => run.Skills.GetValueOrDefault(focus.Id))!.Id);
        }
        else if (run.Task == null)
        {
            SendPrompt(0);
        }
        else if (run.Task.IsWritten && (run.HelperReading += seconds) >= readingSeconds)
        {
            run.HelperReading = 0;
            double accuracy = GetHelperAccuracy(helper);
            double dice = _random.NextDouble();
            FinishTask(dice < accuracy ? 2 : dice < accuracy + (1 - accuracy) * 0.6 ? 1 : 0, run.Task.Type == TaskType.GoodOrBad ? QuickTaskWeight : 1);
        }
    }
}
