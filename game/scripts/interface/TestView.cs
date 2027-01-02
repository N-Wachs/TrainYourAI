using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>The side of the training: tests, curve of the AI Index, finishing and RSI.</summary>
public partial class TestView : Control
{
    private const float ViewWidth = 384;
    private const float Side = 18;
    private const float Inside = ViewWidth - 2 * Side;
    private const float RowHeight = 29;
    private const float RsiSide = 16;
    private const float RsiInside = Inside - 2 * RsiSide;

    private readonly PcInterface _host;
    private readonly TrainingRun _run;
    private readonly List<Action> _updates = [];
    private Section _rsi = null!;

    // Every row of the tests needs these, so they are fetched once for each refresh.
    private AiModel? _rival;
    private TestResult? _rivalScores;
    private TestResult? _newScores;

    public TestView(PcInterface host, TrainingRun run)
    {
        _host = host;
        _run = run;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private Rules Game => _host.Game;

    public override void _Ready()
    {
        Panel panel = Ui.AddPanel(this, 0, 0, ViewWidth, InterfacePage.PageHeight);
        BuildIndex(panel);
        BuildTests(panel);
        BuildButtons(panel);
        _rsi = new Section(GetRsiKey, BuildRsi) { Position = new Vector2(Side, 566) };
        panel.AddChild(_rsi);
    }

    public void Refresh()
    {
        _rival = Game.GetRival(_run.Kind);
        _rivalScores = _rival == null ? null : Game.Measure(_run.Tests, _rival);
        _newScores = _run.IsTesting ? Game.Measure(_run) : null;
        foreach (Action update in _updates)
        {
            update();
        }

        _rsi.Refresh();
    }

    // ---------- tests ----------

    private void BuildIndex(Panel panel)
    {
        Ui.AddTipText(panel, "AI Index", "Sums up what a model can do. The same scale for all models.", Side, 24, 17);
        Label index = Ui.AddDisplay(panel, "", 94, 8, 110, 38, UiStyle.Accent);
        Label last = Ui.AddText(panel, "", ViewWidth - Side - 160, 12, 160, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        Label rivalText = Ui.AddText(panel, "", ViewWidth - Side - 160, 36, 160, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        _updates.Add(() =>
        {
            Ui.Show(index, _run.LastTest is { } test ? Ui.Number(test.Index) : "?");
            Ui.Show(last, _run.PreviousTest is { } previous ? $"last test {Ui.Number(previous.Index)}" : "");
            Ui.Show(rivalText, _rival is { } rival ? $"{rival.Name} {Ui.Number(Game.GetIndex(rival))}" : "");
        });
    }

    private void BuildTests(Panel panel)
    {
        const float top = 70;
        Ui.AddText(panel, "Test", Side, top, 60, 15, UiStyle.SoftText);
        AddColumn(panel, "Now", 246, top);
        AddColumn(panel, "Last", 292, top);
        Label rivalTitle = AddColumn(panel, "Rival", ViewWidth - Side, top);
        _updates.Add(() => rivalTitle.Visible = _rival != null);

        List<string> own = Game.Data.GetModelKind(_run.Kind).Focuses;
        for (int number = 0; number < _run.Tests.Count; number++)
        {
            int index = number;
            AiTest test = Game.Data.Balance.Tests.First(other => other.Name == _run.Tests[index]);
            float y = top + 24 + number * RowHeight;
            bool isOwn = own.Contains(test.Focus);
            Label name = Ui.AddText(panel, test.Name, Side, y, 146, 16, isOwn ? UiStyle.Gold : UiStyle.Text);
            name.MouseFilter = MouseFilterEnum.Pass;
            Ui.SetTip(name, $"{test.About} Practise {Game.Data.GetFocus(test.Focus).Name} for it.");
            UiBar bar = Ui.AddBar(panel, 164, y + 8, 44, 9, isOwn ? UiStyle.Gold : null);
            Label now = AddColumn(panel, "", 246, y, true);
            Label last = AddColumn(panel, "", 292, y);
            Label rival = AddColumn(panel, "", ViewWidth - Side, y);
            _updates.Add(() =>
            {
                double? score = GetScore(index, out bool isBusy);
                bar.Value = (score ?? 0) / 100;
                Ui.Show(now, isBusy ? "..." : FormatScore(score));
                TestResult? before = _run.IsTesting ? _run.LastTest : _run.PreviousTest;
                Ui.Show(last, FormatScore(before?.Scores[index]));
                Ui.Show(rival, FormatScore(_rivalScores?.Scores[index]));
            });
        }

        var curve = new IndexCurve(_run) { Position = new Vector2(Side, 278), Size = new Vector2(Inside, 156) };
        panel.AddChild(curve);
        _updates.Add(curve.Refresh);
    }

    /// <summary>During a test the new results appear one after the other.</summary>
    private double? GetScore(int index, out bool isBusy)
    {
        isBusy = false;
        if (!_run.IsTesting)
        {
            return _run.LastTest?.Scores[index];
        }

        double done = (1 - _run.TestSecondsLeft / Math.Max(0.01, _run.TestSecondsTotal)) * _run.Tests.Count;
        isBusy = index == (int)done;
        return index < (int)done ? _newScores?.Scores[index] : null;
    }

    private static string FormatScore(double? score) => score is { } value ? Ui.Number(value, value < 9.95 ? "0.0" : "0") : "";

    private static Label AddColumn(Panel panel, string text, float right, float y, bool isStrong = false) =>
        Ui.AddText(panel, text, right - 50, y, 50, isStrong ? 17 : 16, isStrong ? UiStyle.Text : UiStyle.SoftText, isStrong ? 600 : 400, HorizontalAlignment.Right);

    // ---------- buttons ----------

    private void BuildButtons(Panel panel)
    {
        Label note = Ui.AddParagraph(panel, "", Side, 438, Inside, 16);
        note.Size = new Vector2(Inside, 48);
        note.VerticalAlignment = VerticalAlignment.Center;
        const float half = (Inside - 12) / 2;
        UiButton test = Ui.AddButton(panel, "", Side, 496, half, 50, () => Game.StartTest());
        UiButton finish = Ui.AddButton(panel, "Finish training", Side + half + 12, 496, half, 50, () => Game.FinishTraining(), ButtonLook.Main);
        UiBar progress = Ui.AddBar(panel, Side + 12, 538, half - 24, 4);
        _updates.Add(() =>
        {
            Ui.Show(note, GetNote());
            Ui.Show(test, _run.IsTesting ? "Testing" : $"Run tests, {Math.Round(Game.GetTestSeconds(_run)):0} s");
            test.Disabled = _run.IsTesting || Game.TrainingPcs(_run).Count == 0;
            progress.Visible = _run.IsTesting;
            progress.Value = _run.IsTesting ? 1 - _run.TestSecondsLeft / Math.Max(0.01, _run.TestSecondsTotal) : 0;
            finish.ConfirmText = _run.RatingCount < 8 ? "Already finish?" : null;
            Ui.SetTip(finish, "A finished model never changes again.");
        });
    }

    private string GetNote()
    {
        if (_run.IsTesting)
        {
            return "The training pauses while the model answers the tests.";
        }

        if (_run.LastTest is not { } now)
        {
            return _run.RatingCount < 5 ? "Rate some answers, then test how good the model is." : "Run the tests to see how good the model is.";
        }

        int since = _run.RatingCount - now.RatingCount;
        if (since >= 5)
        {
            return $"{since} ratings since the last test. Test again to see the progress.";
        }

        if (_run.PreviousTest is not { } before)
        {
            return "Practise what the tests show as weak, then test again.";
        }

        double change = now.Index - before.Index;
        return change < -0.05 ? $"{Ui.Number(-change)} points worse than in the last test. Read more carefully."
            : change < 0.15 ? "Hardly any progress since the last test. Time to finish it?"
            : $"{Ui.Number(change)} points better than in the last test.";
    }

    // ---------- RSI ----------

    private string GetRsiKey()
    {
        Pc? pc = Game.RsiMachine;
        return $"{Game.IsRsiRating} {Game.IsRsiGoalReached} {_run.TestHistory.Count} {(pc == null ? "" : $"{Game.GetMachineName(pc)} {pc.Job.ModelId} {pc.Job.FocusIds.Count} {pc.Job.TestEvery} {pc.Job.TargetIndex} {Game.GetJobProblem(pc)}")} "
            + $"{Game.State.Models.Count} {string.Join(',', Game.State.Pcs.Select(Game.IsFree))}";
    }

    /// <summary>The compact RSI part: what runs now, everything else is on the page of the machines.</summary>
    private void BuildRsi(Section section)
    {
        if (Game.IsRsiGoalReached && Game.RsiMachine is { } goalPc && Game.GetJobModel(goalPc) is { } goalModel && _run.LastTest is { } reached)
        {
            BuildGoalReached(section, goalPc, goalModel, reached);
            return;
        }

        Panel panel = Ui.AddField(section, 0, 0, Inside, 184);
        Ui.AddTipText(panel, "RSI", "Recursive self-improvement: a finished model rates for you and makes the next one better. It needs a machine of its own.", RsiSide, 11, 18, UiStyle.Gold, 600);
        if (Game.IsRsiRating && Game.RsiMachine is { } pc && Game.GetJobModel(pc) is { } model)
        {
            BuildRating(section, panel, pc, model);
            return;
        }

        (string text, string button, Pc? target, bool isOffer) = GetOffer();
        Ui.AddParagraph(panel, text, RsiSide, 40, RsiInside, 16);
        Ui.AddButton(panel, button, RsiSide, 128, RsiInside, 42, () =>
        {
            if (target != null)
            {
                _host.OpenMachine(target);
            }
            else
            {
                _host.OpenPage(InterfacePageId.Machines);
            }
        }, isOffer ? ButtonLook.Main : ButtonLook.Normal, 18);
    }

    private void BuildGoalReached(Section section, Pc pc, AiModel model, TestResult reached)
    {
        Panel panel = Ui.AddPanel(section, 0, 0, Inside, 184, UiStyle.Field, UiStyle.PanelRadius, UiStyle.Good);
        Ui.AddTipText(panel, "RSI", "Recursive self-improvement: paused because the model reached your target index.", RsiSide, 11, 18, UiStyle.Good, 600);
        Ui.AddBadge(panel, "GOAL REACHED", RsiSide + 42, 11, 118, 24, 13, UiStyle.Good, 0.18f);
        Ui.AddText(panel, $"{model.Name} on {Game.GetMachineName(pc)}", RsiSide + 166, 13, Inside - RsiSide - 166 - RsiSide, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        Ui.AddText(panel, $"Index {Ui.Number(reached.Index)} reached your goal of {Ui.Number(pc.Job.TargetIndex, "0.#")}", RsiSide, 46, RsiInside, 18, UiStyle.Text, 600);
        Ui.AddParagraph(panel, "RSI is paused. Finish the model or raise the goal.", RsiSide, 76, RsiInside, 16, UiStyle.SoftText);
        Ui.AddButton(panel, "Change it in Machines", RsiSide, 128, RsiInside, 42, () => _host.OpenMachine(pc), ButtonLook.Normal, 18);
    }

    private void BuildRating(Section section, Panel panel, Pc pc, AiModel model)
    {
        Ui.AddText(panel, $"{model.Name} on {Game.GetMachineName(pc)}", 70, 13, Inside - 70 - RsiSide, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        Label progress = Ui.AddText(panel, "", RsiSide, 40, RsiInside, 17);
        UiBar bar = Ui.AddBar(panel, RsiSide, 72, RsiInside, 7, UiStyle.Gold);
        bar.IsTimer = true;
        Label accuracy = Ui.AddText(panel, "", RsiSide, 89, RsiInside, 16, UiStyle.SoftText);
        Ui.AddButton(panel, "Change it in Machines", RsiSide, 128, RsiInside, 42, () => _host.OpenMachine(pc), ButtonLook.Normal, 18);
        section.Track(() =>
        {
            Ui.Show(progress, MachineTexts.GetRsiProgress(Game, pc));
            bar.Value = MachineLook.GetRsiShare(Game, pc);
            string focuses = pc.Job.FocusIds.Count == 0 ? "All focuses"
                : Game.GetRsiFocuses(_run, pc.Job).Count is var count && count == 1 ? "1 chosen focus" : $"{count} chosen focuses";
            string autoTest = pc.Job.TestEvery > 0 ? $", test every {pc.Job.TestEvery}" : "";
            string goal = pc.Job.TargetIndex > 0 ? $", stop at {Ui.Number(pc.Job.TargetIndex, "0.#")}" : "";
            Ui.Show(accuracy, pc.Job.TestEvery > 0 || pc.Job.TargetIndex > 0
                ? $"{focuses}{autoTest}{goal}"
                : $"{focuses}, finds the best in {Ui.Percent(Game.GetHelperAccuracy(model))}");
        });
    }

    /// <summary>Why nobody rates for the player, and where to change it.</summary>
    private (string Text, string Button, Pc? Target, bool IsOffer) GetOffer()
    {
        const string open = "Open Machines";
        if (Game.State.Models.Count == 0)
        {
            return ("A finished model can rate the answers for you. Finish your first training for it.", open, null, false);
        }

        if (Game.RsiMachine is { } waiting)
        {
            string name = Game.GetMachineName(waiting);
            string text = !Game.State.IsFuseTripped && !Game.IsRunning(waiting) ? $"{name} has this job, but is switched off."
                : Game.GetRsiFocuses(_run, waiting.Job).Count == 0 ? $"{name} waits, this model has none of its focuses."
                : $"{name} has this job, but it waits. {Game.GetJobProblem(waiting)}.";
            return (text, open, waiting, false);
        }

        Pc[] free = [.. Game.State.Pcs.Where(Game.IsFree)];
        if (free.FirstOrDefault(pc => Game.State.Models.Exists(model => Game.GetRsiProblem(model, pc) == null)) is { } offer)
        {
            string name = Game.GetMachineName(offer);
            return ($"{name} is free. A finished model can rate the answers for you there.", $"Give {name} the job", offer, true);
        }

        return (free.Length > 0 ? $"{Game.GetMachineName(free[0])} is free, but no finished model fits into it."
            : Game.State.Pcs.Count == 1 ? "A second PC can do it: a finished model rates the answers for you."
            : "All other machines are busy or switched off.", open, free.FirstOrDefault(), false);
    }
}
