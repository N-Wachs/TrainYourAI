using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>The result of a training: compare the new model and decide whether to keep it. Covers the training page, the dock stays free.</summary>
public partial class ResultDialog : Control
{
    private const float DialogWidth = 1120;
    private const float DialogHeight = 540;

    private readonly PcInterface _host;
    private readonly AiModel _model;

    public ResultDialog(PcInterface host, AiModel model)
    {
        _host = host;
        _model = model;
        Size = new Vector2(InterfacePage.PageWidth, InterfacePage.PageHeight);
        MouseFilter = MouseFilterEnum.Stop;
    }

    public override void _Ready()
    {
        AddChild(new ColorRect { Color = new Color(0, 0, 0, 0.6f), Size = Size, MouseFilter = MouseFilterEnum.Ignore });
        Panel window = Ui.AddPanel(this, (Size.X - DialogWidth) / 2, (Size.Y - DialogHeight) / 2, DialogWidth, DialogHeight, UiStyle.Face, 24);
        window.PivotOffset = window.Size / 2;
        window.Scale = Vector2.One * 0.93f;
        window.Modulate = new Color(1, 1, 1, 0);
        Tween tween = window.CreateTween().SetParallel();
        tween.TweenProperty(window, "scale", Vector2.One, 0.25).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(window, "modulate:a", 1f, 0.2);

        string kind = _host.Game.Data.GetModelKind(_model.Kind).Name;
        Ui.AddText(window, $"{kind} model, {MachineTexts.Parameters(_model.Parameters)} parameters", 0, 22, DialogWidth, 20, UiStyle.SoftText, 400, HorizontalAlignment.Center);
        Ui.AddDisplay(window, $"AI Index {Ui.Number(_host.Game.GetIndex(_model))}", 0, 46, DialogWidth, 60, null, HorizontalAlignment.Center);
        AddSamples(Ui.AddField(window, 20, 146, 532, 304));
        AddTests(Ui.AddField(window, 568, 146, 532, 304));

        UiButton throwAway = Ui.AddButton(window, "Throw it away", 20, 470, 220, 50, _host.Game.DiscardFinishedModel, ButtonLook.Normal, 21);
        throwAway.ConfirmText = "Really delete it?";
        Ui.AddButton(window, "Keep it", 640, 470, 130, 50, () => _host.Game.KeepModel(), ButtonLook.Normal, 21);
        Ui.AddButton(window, "Keep, quantize and release", 784, 470, 316, 50, () =>
        {
            if (_host.Game.KeepModel() is { } kept)
            {
                _host.OpenMarket(kept);
            }
            else if (_host.Game.IsCopy)
            {
                _host.OpenMarketWhenKept(_model.Id);
            }
        }, ButtonLook.Main, 21);
    }

    private void AddSamples(Panel panel)
    {
        Ui.AddText(panel, "What it says", 18, 12, 300, 19, null, 600);
        float y = 48;
        (string question, string answer) = _host.Game.Ask(_model);
        Label title = Ui.AddParagraph(panel, question, 18, y, 496, 16);
        y += title.Size.Y + 6;
        int size = 19;
        while (size > 13 && y + Ui.GetTextHeight(answer, 496, size) > panel.Size.Y - 14)
        {
            size--;
        }

        Ui.AddParagraph(panel, answer, 18, y, 496, size, UiStyle.Text);
    }

    private void AddTests(Panel panel)
    {
        IReadOnlyList<string> tests = _host.LastTests.Count > 0 ? _host.LastTests : ChooseTests();
        AiModel? rival = _host.Game.GetRival(_model.Kind);
        TestResult now = _host.Game.Measure(tests, _model);
        TestResult? before = rival == null ? null : _host.Game.Measure(tests, rival);
        Ui.AddText(panel, "Test", 18, 10, 100, 15, UiStyle.SoftText);
        Ui.AddText(panel, "New", 360, 10, 60, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        if (rival != null)
        {
            Ui.AddText(panel, rival.Name, 414, 10, 100, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        }

        List<string> own = _host.Game.Data.GetModelKind(_model.Kind).Focuses;
        float y = 36;
        for (int index = 0; index < tests.Count; index++)
        {
            AiTest test = _host.Game.Data.Balance.Tests.First(other => other.Name == tests[index]);
            Color color = own.Contains(test.Focus) ? UiStyle.Gold : UiStyle.Text;
            Ui.AddText(panel, test.Name, 18, y, 170, 18, color);
            Ui.AddBar(panel, 194, y + 9, 170, 10, own.Contains(test.Focus) ? UiStyle.Gold : UiStyle.Accent).Value = now.Scores[index] / 100;
            Ui.AddText(panel, Ui.Number(now.Scores[index], "0"), 370, y, 50, 18, null, 600, HorizontalAlignment.Right);
            if (before != null)
            {
                Ui.AddText(panel, Ui.Number(before.Scores[index], "0"), 444, y, 70, 18, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            }

            y += 35;
        }

        Ui.AddPanel(panel, 18, y + 2, 496, 1, UiStyle.Line, 0);
        Ui.AddText(panel, "AI Index", 18, y + 10, 170, 18);
        Ui.AddText(panel, Ui.Number(now.Index), 360, y + 10, 60, 18, null, 600, HorizontalAlignment.Right);
        if (before != null)
        {
            Ui.AddText(panel, Ui.Number(before.Index), 434, y + 10, 80, 18, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        }
    }

    /// <summary>Only needed after loading a game that was saved while this dialog was open.</summary>
    private List<string> ChooseTests()
    {
        List<string> own = _host.Game.Data.GetModelKind(_model.Kind).Focuses;
        double size = (Math.Log10(_model.Parameters) - 3) / 8.8;
        return [.. _host.Game.Data.Balance.Tests
            .OrderBy(test => own.Contains(test.Focus) ? -1 : Math.Abs(test.Difficulty - size))
            .Take(TrainYourAI.Simulation.Game.TestsPerRun)
            .OrderBy(test => test.Difficulty)
            .Select(test => test.Name)];
    }
}
