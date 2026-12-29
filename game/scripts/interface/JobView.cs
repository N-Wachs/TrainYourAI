using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>The running job of a machine with its live values, and the buttons to stop or change it.</summary>
public partial class JobView : Control
{
    private const float Space = 10;
    private const float ButtonY = 694;
    private const float ButtonHeight = 56;
    private const int MostFinds = 10;

    private readonly PcInterface _host;
    private readonly Pc _pc;
    private readonly float _width;
    private readonly Section _content;

    public JobView(PcInterface host, Pc pc, float width)
    {
        _host = host;
        _pc = pc;
        _width = width;
        MouseFilter = MouseFilterEnum.Ignore;
        _content = new Section(GetKey, Build);
        AddChild(_content);
    }

    private Rules Game => _host.Game;

    private float FactWidth => (_width - 2 * Space) / 3;

    public void Refresh() => _content.Refresh();

    private Tokenizer FindTokenizer() =>
        Game.GetSearchTokenizer(_pc) ?? Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _pc.Job.TokenizerId) ?? Game.State.Tokenizers[0];

    private string GetKey() => _pc.Job.Type switch
    {
        MachineJobType.Training => $"{MachineTexts.GetRunName(Game)} {Game.IsRunning(_pc)}",
        MachineJobType.TokenSearch => $"search {MachineTexts.GetSearchPause(Game)} {FindTokenizer().Id} {Game.IsRunning(_pc)}",
        _ => $"{Game.IsRunning(_pc)}",
    };

    private void Build(Section section)
    {
        float y = 57;
        if (!Game.IsRunning(_pc))
        {
            string what = _pc.Job.Type == MachineJobType.Training ? "training" : "job";
            string text = Game.State.IsFuseTripped ? $"No power. The {what} continues as soon as you flip the switch at the fuse box."
                : $"Switched off. The {what} continues as soon as you switch {Game.GetMachineName(_pc)} on in the garage.";
            Ui.AddText(section, text, 0, y + 3, _width, 17, UiStyle.Gold);
            y += 33;
        }

        if (_pc.Job.Type == MachineJobType.Training)
        {
            BuildTraining(section, y);
        }
        else if (Game.GetJobModel(_pc) is { } model)
        {
            y = BuildModel(section, y, model.Name, $"{MachineTexts.Parameters(model.Parameters)} parameters", model.Parameters);
            if (_pc.Job.Type == MachineJobType.Rsi)
            {
                BuildRsi(section, y, model);
            }
            else
            {
                BuildSearch(section, y, model, FindTokenizer());
            }
        }
    }

    /// <summary>Which model works here and whether it fits.</summary>
    private float BuildModel(Section section, float y, string name, string about, double parameters)
    {
        Ui.AddText(section, name, 0, y + 4, _width, 21, null, 600);
        float left = Ui.Measure(name, 21, 600) + 14;
        Ui.AddText(section, about, left, y + 7, _width - left, 19, UiStyle.SoftText);
        Label fit = MachineLook.AddFit(section, 0, y + 42, _width);
        section.Track(() => MachineLook.ShowFit(fit, Game, parameters, _pc));
        return y + 80;
    }

    private void BuildTraining(Section section, float y)
    {
        if (Game.State.Run is not { } run)
        {
            return;
        }

        y = BuildModel(section, y, MachineTexts.GetRunName(Game), $"{MachineTexts.Parameters(run.Parameters)} parameters, {Game.Data.GetModelKind(run.Kind).Name}", run.Parameters);
        Label index = MachineLook.AddFact(section, 0, y, FactWidth, "AI Index");
        Label ratings = MachineLook.AddFact(section, FactWidth + Space, y, FactWidth, "Ratings");
        Label rater = MachineLook.AddFact(section, 2 * (FactWidth + Space), y, FactWidth, "Rated by");
        section.Track(() =>
        {
            Ui.Show(index, run.LastTest is { } test ? Ui.Number(test.Index) : "?");
            Ui.Show(ratings, FormattableString.Invariant($"{run.RatingCount:N0}"));
            Ui.Show(rater, Game.IsRsiRating && Game.RsiMachine is { } pc ? Game.GetJobModel(pc)?.Name ?? "" : "you");
        });
        Ui.AddParagraph(section, "There is one training at a time. This machine is free again when the training is finished.", 0, y + MachineLook.FactHeight + 14, _width, 17);
        Ui.AddButton(section, "Open the training", 0, ButtonY, _width, ButtonHeight, () => _host.OpenPage(InterfacePageId.Training), ButtonLook.Main, 21);
    }

    // ---------- RSI ----------

    private void BuildRsi(Section section, float y, AiModel model)
    {
        Label accuracy = MachineLook.AddFact(section, 0, y, FactWidth, "Finds the best answer", NewJobView.AccuracyTip);
        Panel field = Ui.AddPanel(section, FactWidth + Space, y, _width - FactWidth - Space, MachineLook.FactHeight, UiStyle.Field, 12);
        Label works = Ui.AddText(field, "", 14, 9, field.Size.X - 24, 16, UiStyle.SoftText);
        Label progress = Ui.AddText(field, "", 14, 32, field.Size.X - 24, 20, null, 600);
        y += MachineLook.FactHeight + 11;

        TipLabel reading = Ui.AddTipText(section, "", "", 0, y, 17);
        UiBar bar = Ui.AddBar(section, 0, y + 31, _width, 10, UiStyle.Gold);
        bar.IsTimer = true;
        y += 52;

        var goals = new RsiGoalChoice(_host, _width, () => _pc.Job.TestEvery, () => _pc.Job.TargetIndex,
            (testEvery, targetIndex) => Game.StartRsi(model, _pc, _pc.Job.FocusIds, testEvery, targetIndex), !Game.IsRunning(_pc))
        {
            Position = new Vector2(0, y),
        };
        section.AddChild(goals);
        y += RsiGoalChoice.ControlHeight + 8;

        var focuses = new FocusChoice(_host, _width, () => _pc.Job.FocusIds,
            chosen => Game.StartRsi(model, _pc, chosen, _pc.Job.TestEvery, _pc.Job.TargetIndex), !Game.IsRunning(_pc)) { Position = new Vector2(0, y) };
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

    // ---------- token search ----------

    private void BuildSearch(Section section, float y, AiModel model, Tokenizer tokenizer)
    {
        MachineJob job = _pc.Job;
        string? pause = MachineTexts.GetSearchPause(Game);
        y -= 4;
        if (pause != null)
        {
            BuildPause(section, y);
            y += 126;
        }
        else
        {
            Panel field = Ui.AddField(section, 0, y, _width, 77);
            Label attempt = Ui.AddText(field, "", 18, 15, 360, 19, null, 600);
            Label left = Ui.AddText(field, "", _width - 18 - 200, 15, 200, 19, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            UiBar bar = Ui.AddBar(field, 18, 51, _width - 36, 10, UiStyle.Teal);
            bar.IsTimer = true;
            section.Track(() =>
            {
                double seconds = Game.GetTokenSearchSeconds(model, _pc);
                int maxTokens = Game.GetMaxTokensPerAttempt();
                string multi = maxTokens > 1 ? $" (up to {maxTokens} tokens)" : "";
                Ui.Show(attempt, FormattableString.Invariant($"Attempt {job.Attempts + 1:N0}{multi}"));
                Ui.Show(left, Game.IsRunning(_pc) ? $"{Math.Max(0, Math.Ceiling(seconds - job.Seconds)):0} s left" : "stopped");
                bar.Value = Game.IsRunning(_pc) ? job.Seconds / seconds : 0;
            });
            y += 91;
        }

        Label takes = MachineLook.AddFact(section, 0, y, FactWidth, "One attempt takes");
        Label quality = MachineLook.AddFact(section, FactWidth + Space, y, FactWidth, "Token quality", NewJobView.QualityTip);
        Label found = MachineLook.AddFact(section, 2 * (FactWidth + Space), y, FactWidth, "Found so far");
        section.Track(() =>
        {
            Ui.Show(takes, MachineTexts.GetAttempt(Game, model, _pc));
            Ui.Show(quality, Ui.Percent(Game.GetTokenSearchChance(model)));
            Ui.Show(found, FormattableString.Invariant($"{job.Found:N0}"));
        });
        y += MachineLook.FactHeight + 14;

        Ui.AddText(section, "Last finds", 0, y, _width, 19, null, 600);
        Section finds = section.AddSection(() => $"{job.Found} {tokenizer.Tokens.Count}", part => BuildFinds(part, job, tokenizer));
        finds.Position = new Vector2(0, y + 35);
        y += 113;

        Ui.AddText(section, tokenizer.Name, 0, y, _width, 19, null, 600);
        Label tokens = Ui.AddText(section, "", 0, y + 36, 300, 19);
        Label letters = Ui.AddText(section, "", _width - 300, y + 36, 300, 19, UiStyle.Good, 400, HorizontalAlignment.Right);
        UiBar full = Ui.AddBar(section, 0, y + 72, _width);
        Label texts = Ui.AddText(section, "", 0, y + 92, _width, 17, UiStyle.SoftText);
        section.Track(() =>
        {
            bool isFull = MachineTexts.IsFull(Game, tokenizer);
            Ui.Show(tokens, MachineLook.GetTokenCount(Game, tokenizer));
            Ui.Show(letters, $"{Ui.Number(Game.GetTokenizerSpeed(tokenizer), "0.00")} letters per token");
            full.Value = (double)tokenizer.Tokens.Count / Game.TokenLimit;
            full.SetColor(isFull ? UiStyle.Gold : UiStyle.Accent);
            string replaces = isFull && pause == null ? $". Replaces unused tokens first, {MachineLook.CountUseless(Game, tokenizer)} are left." : "";
            Ui.Show(texts, MachineLook.GetTexts(Game, tokenizer) + replaces);
        });

        float half = (_width - 12) / 2;
        Ui.AddButton(section, "Open the tokenizer", 0, ButtonY, half, ButtonHeight, () => _host.OpenTokenizer(tokenizer));
        Ui.AddButton(section, "Stop token search", half + 12, ButtonY, half, ButtonHeight, () => Game.StopJob(_pc));
    }

    private void BuildPause(Section section, float y)
    {
        bool allFull = Game.State.Tokenizers.All(tokenizer => MachineTexts.IsFull(Game, tokenizer));
        bool single = Game.State.Tokenizers.Count == 1;
        Panel field = Ui.AddField(section, 0, y, _width, 112);
        string title = allFull
            ? single ? $"Paused, {Game.State.Tokenizers[0].Name} is full" : "Paused, all tokenizers are full"
            : single ? $"Paused, {Game.State.Tokenizers[0].Name} has all useful tokens" : "Paused, all tokenizers have all useful tokens";
        Ui.AddText(field, title, 18, 15, _width - 36, 19, UiStyle.Gold, 600);
        Ui.AddParagraph(field, allFull
            ? FormattableString.Invariant($"All {Game.TokenLimit:N0} tokens are used. The search continues automatically when you delete tokens, create a new tokenizer or get more VRAM and RAM.")
            : "No other token would help with the texts. The search continues automatically when a tokenizer gets more texts.", 18, 50, _width - 36, 17);
    }

    /// <summary>The newest tokens of the tokenizer, because only the last one is known for every machine.</summary>
    private void BuildFinds(Section section, MachineJob job, Tokenizer tokenizer)
    {
        if (job.LastToken == null)
        {
            Ui.AddText(section, "Nothing yet.", 0, 3, _width, 17, UiStyle.SoftText);
            return;
        }

        float x = 0;
        float y = 0;
        IEnumerable<string> newest = tokenizer.Tokens.AsEnumerable().Reverse().Where(token => token != job.LastToken).Take(Math.Min(job.Found, MostFinds) - 1);
        foreach (string token in newest.Prepend(job.LastToken))
        {
            float width = UiStyle.CodeFont.GetStringSize(token, HorizontalAlignment.Left, -1, 17).X + 20;
            if (x > 0 && x + width > _width)
            {
                if (y > 0)
                {
                    break;
                }

                x = 0;
                y += 37;
            }

            Panel chip = Ui.AddPanel(section, x, y, width, 30, UiStyle.GetTokenColor(token), 8);
            Ui.AddText(chip, token, 0, 3, width, 17, UiStyle.TokenText, 600, HorizontalAlignment.Center).AddThemeFontOverride("font", UiStyle.CodeFont);
            x += width + 7;
        }
    }
}
