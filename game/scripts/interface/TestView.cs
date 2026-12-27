using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>The side of the training: tests, curve of the AI Index, finishing and the RSI helper.</summary>
public partial class TestView : Control
{
    private const float ViewWidth = 384;
    private const float Side = 18;
    private const float Inside = ViewWidth - 2 * Side;
    private const float RowHeight = 29;

    private readonly PcInterface _host;
    private readonly TrainingRun _run;
    private readonly List<Action> _updates = [];
    private Section _helper = null!;
    private int _helperIndex;
    private int _helperPc = -1;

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
        _helper = new Section(GetHelperKey, BuildHelper) { Position = new Vector2(Side, 566) };
        panel.AddChild(_helper);
    }

    public void Refresh()
    {
        foreach (Action update in _updates)
        {
            update();
        }

        _helper.Refresh();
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
            Ui.Show(rivalText, GetRival() is { } rival ? $"{rival.Name} {Ui.Number(Game.GetIndex(rival))}" : "");
        });
    }

    private void BuildTests(Panel panel)
    {
        const float top = 70;
        Ui.AddText(panel, "Test", Side, top, 60, 15, UiStyle.SoftText);
        AddColumn(panel, "Now", 246, top);
        AddColumn(panel, "Last", 292, top);
        Label rivalTitle = AddColumn(panel, "Rival", ViewWidth - Side, top);
        _updates.Add(() => rivalTitle.Visible = GetRival() != null);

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
                Ui.Show(rival, GetRival() is { } model ? FormatScore(Game.Measure(_run.Tests, model).Scores[index]) : "");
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
        return index < (int)done ? Game.Measure(_run).Scores[index] : null;
    }

    private AiModel? GetRival() => Game.GetRival(_run.Kind);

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

    private string GetHelperKey() =>
        $"{_run.HelperModelId} {_run.HelperPc} {_helperIndex} {_helperPc} {Game.State.Pcs.Count} {string.Join(',', Game.State.Models.Select(model => model.Id))} {string.Join(',', Game.State.Pcs.Select(pc => pc.IsOn))}";

    private void BuildHelper(Section section)
    {
        Panel panel = Ui.AddField(section, 0, 0, Inside, 184);
        Ui.AddTipText(panel, "RSI", "Recursive self-improvement: a finished model rates for you and makes the next one better. It occupies a whole PC and is wrong as often as it is bad.", 16, 10, 18, UiStyle.Gold, 600);
        if (_run.HelperModelId is { } id && Game.State.Models.Find(model => model.Id == id) is { } helper)
        {
            Ui.AddText(panel, $"{helper.Name} rates on PC {_run.HelperPc + 1}", 16, 48, Inside - 32, 19, null, 600);
            AddAccuracy(section, panel, helper, 78);
            Ui.AddButton(panel, "Stop the helper", 16, 128, Inside - 32, 42, Game.StopHelper);
            return;
        }

        if (Game.State.Pcs.Count < 2 || Game.State.Models.Count == 0)
        {
            Ui.AddParagraph(panel, Game.State.Pcs.Count < 2
                ? "With a second PC, a finished model can rate the answers for you. The place for it is in the shop."
                : "A finished model can rate for you. Keep your first one.", 16, 46, Inside - 32, 17);
            return;
        }

        List<AiModel> models = [.. Game.State.Models.OrderByDescending(Game.GetHelperAccuracy)];
        _helperIndex = Math.Clamp(_helperIndex, 0, models.Count - 1);
        if (_helperPc < 0 || _helperPc >= Game.State.Pcs.Count)
        {
            _helperPc = Math.Max(0, Enumerable.Range(0, Game.State.Pcs.Count).FirstOrDefault(index => Game.GetHelperProblem(models[_helperIndex], index) == null, 1));
        }

        AiModel chosen = models[_helperIndex];
        AddArrow(panel, "<", 64, -1, models.Count);
        Ui.AddText(panel, $"{chosen.Name}, {NumberTexts.Parameters(chosen.Parameters)}", 98, 10, Inside - 98 - 48, 16, null, 600, HorizontalAlignment.Center);
        AddArrow(panel, ">", Inside - 46, 1, models.Count);

        float x = 16;
        int count = Game.State.Pcs.Count;
        float width = (Inside - 32 - (count - 1) * 6) / count;
        for (int index = 0; index < count; index++)
        {
            int number = index;
            UiButton button = Ui.AddButton(panel, count > 4 ? $"{index + 1}" : $"PC {index + 1}", x, 48, width, 32, () => _helperPc = number, ButtonLook.Normal, 16);
            button.SetSelected(index == _helperPc);
            Pc pc = Game.State.Pcs[index];
            Ui.SetTip(button, $"PC {index + 1} has {NumberTexts.Memory(Game.GetVram([pc]))} VRAM and {NumberTexts.Memory(Game.GetRam([pc]))} RAM.");
            x += width + 6;
        }

        AddAccuracy(section, panel, chosen, 86);
        UiButton start = Ui.AddButton(panel, "Let it rate", 16, 130, Inside - 32, 42, () => Game.StartHelper(chosen, _helperPc), ButtonLook.Main);
        section.Track(() =>
        {
            string? problem = Game.GetHelperProblem(chosen, _helperPc);
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? "Let it rate");
        });
    }

    private void AddArrow(Panel panel, string text, float x, int step, int count)
    {
        UiButton arrow = Ui.AddButton(panel, text, x, 7, 30, 30, () => _helperIndex = (_helperIndex + step + count) % count, ButtonLook.Normal, 17);
        arrow.Disabled = count < 2;
    }

    private void AddAccuracy(Section section, Panel panel, AiModel model, float y)
    {
        Label text = Ui.AddText(panel, "", 16, y, Inside - 32, 17, UiStyle.SoftText);
        UiBar bar = Ui.AddBar(panel, 16, y + 28, Inside - 32, 7, UiStyle.Gold);
        section.Track(() =>
        {
            double accuracy = Game.GetHelperAccuracy(model);
            Ui.Show(text, $"Finds the best answer in {Ui.Percent(accuracy)}");
            bar.Value = accuracy;
        });
    }
}
