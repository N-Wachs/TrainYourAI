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
        _pc.Job.Type == MachineJobType.TokenOptimize
            ? Game.GetOptimizeTokenizer(_pc) ?? Game.State.Tokenizers[0]
            : Game.GetSearchTokenizer(_pc) ?? Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _pc.Job.TokenizerId) ?? Game.State.Tokenizers[0];

    private string GetKey() => _pc.Job.Type switch
    {
        MachineJobType.Training => $"{MachineTexts.GetRunName(Game)} {Game.IsRunning(_pc)}",
        MachineJobType.TokenSearch => $"search {MachineTexts.GetSearchPause(Game)} {FindTokenizer().Id} {Game.IsRunning(_pc)}",
        MachineJobType.TokenOptimize => $"opt {MachineTexts.GetOptimizePause(Game)} {FindTokenizer().Id} {Game.IsRunning(_pc)}",
        MachineJobType.Contract => $"contract {_pc.Job.ContractId} {Game.IsRunning(_pc)}",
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
        else if (_pc.Job.Type == MachineJobType.TokenOptimize)
        {
            BuildOptimize(section, y, FindTokenizer());
        }
        else if (Game.GetJobModel(_pc) is { } model)
        {
            if (_pc.Job.Type == MachineJobType.Contract)
            {
                BuildContract(section, y, model);
                return;
            }

            if (_pc.Job.Type == MachineJobType.Rsi)
            {
                Ui.AddText(section, model.Name, 0, y + 4, _width, 21, null, 600);
                float left = Ui.Measure(model.Name, 21, 600) + 14;
                Ui.AddText(section, $"{MachineTexts.Parameters(model.Parameters)} parameters", left, y + 7, _width - left, 19, UiStyle.SoftText);
                BuildRsi(section, y + 44, model);
            }
            else
            {
                y = BuildModel(section, y, model.Name, $"{MachineTexts.Parameters(model.Parameters)} parameters", model.Parameters);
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
            (testEvery, targetIndex) => Game.ChangeRsi(_pc, null, testEvery, targetIndex), !Game.IsRunning(_pc))
        {
            Position = new Vector2(0, y),
        };
        section.AddChild(goals);
        y += RsiGoalChoice.ControlHeight + 8;

        var focuses = new FocusChoice(_host, _width, () => _pc.Job.FocusIds,
            chosen => Game.ChangeRsi(_pc, chosen), !Game.IsRunning(_pc)) { Position = new Vector2(0, y) };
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
        Section finds = section.AddSection(() => $"{job.Found} {tokenizer.Tokens.Count} {Game.GetUsedSlots(tokenizer)}", part => BuildFinds(part, job, tokenizer));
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
            full.Value = (double)Game.GetUsedSlots(tokenizer) / Math.Max(1, Game.TokenLimit);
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
            ? FormattableString.Invariant($"All {Game.TokenLimit:N0} slots are used. The search continues automatically when you delete tokens, create a new tokenizer or get more VRAM and RAM.")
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

    // ---------- CPU token optimizer ----------

    private void BuildOptimize(Section section, float y, Tokenizer tokenizer)
    {
        MachineJob job = _pc.Job;
        string? pause = MachineTexts.GetOptimizePause(Game);
        Ui.AddText(section, "CPU Tokenizer Optimizer", 0, y + 4, 280, 21, null, 600);
        Ui.AddText(section, $"{Game.GetCpuName(_pc)} - no model needed", 286, y + 7, _width - 286, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        y += 44;

        if (pause != null)
        {
            Panel field = Ui.AddField(section, 0, y, _width, 96);
            string title = Game.State.Tokenizers.Count == 1
                ? $"Paused, {Game.State.Tokenizers[0].Name} is optimized"
                : "Paused, all tokenizers are optimized";
            Ui.AddText(field, title, 18, 14, _width - 36, 18, UiStyle.Gold, 600);
            Ui.AddParagraph(field,
                "No remaining swap improves speed. Optimization resumes automatically when you add texts, delete tokens, create a tokenizer or get more memory.",
                18, 44, _width - 36, 15);
            y += 110;
        }
        else
        {
            Panel field = Ui.AddField(section, 0, y, _width, 84);
            Label pass = Ui.AddText(field, "", 18, 13, 380, 18, null, 600);
            Label left = Ui.AddText(field, "", _width - 18 - 180, 13, 180, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            UiBar bar = Ui.AddBar(field, 18, 46, _width - 36, 10, UiStyle.Violet);
            bar.IsTimer = true;
            Ui.AddText(field, "Drops unused or rare tokens and tests stronger replacements.", 18, 60, _width - 36, 14, UiStyle.SoftText);
            section.Track(() =>
            {
                double seconds = Game.GetTokenOptimizeSeconds(_pc);
                Ui.Show(pass, $"Pass {job.Attempts + 1:N0} - {tokenizer.Name}");
                Ui.Show(left, Game.IsRunning(_pc) ? $"{Math.Max(0, Math.Ceiling(seconds - job.Seconds)):0} s left" : "stopped");
                bar.Value = Game.IsRunning(_pc) ? job.Seconds / seconds : 0;
            });
            y += 98;
        }

        Label takes = MachineLook.AddFact(section, 0, y, FactWidth, "One pass takes");
        Label swapped = MachineLook.AddFact(section, FactWidth + Space, y, FactWidth, "Tokens swapped");
        Label rare = MachineLook.AddFact(section, 2 * (FactWidth + Space), y, FactWidth, "Rare left");
        section.Track(() =>
        {
            Ui.Show(takes, FormattableString.Invariant($"{Math.Round(Game.GetTokenOptimizeSeconds(_pc)):0} s"));
            Ui.Show(swapped, FormattableString.Invariant($"{job.Found:N0}"), UiStyle.Violet);
            Ui.Show(rare, FormattableString.Invariant($"{Game.CountRareTokens(tokenizer):N0}"));
        });
        y += MachineLook.FactHeight + 16;

        Ui.AddText(section, "Recent swaps", 0, y, _width, 19, null, 600);
        Section swaps = section.AddSection(() => $"{job.Found} {job.LastToken}", part => BuildSwaps(part, job));
        swaps.Position = new Vector2(0, y + 32);
        y += 116;

        Ui.AddText(section, tokenizer.Name, 0, y, _width, 19, null, 600);
        Label tokens = Ui.AddText(section, "", 0, y + 34, 300, 18);
        Label letters = Ui.AddText(section, "", _width - 300, y + 34, 300, 18, UiStyle.Good, 400, HorizontalAlignment.Right);
        UiBar full = Ui.AddBar(section, 0, y + 66, _width);
        Label texts = Ui.AddText(section, "", 0, y + 84, _width, 16, UiStyle.SoftText);
        section.Track(() =>
        {
            bool isFull = MachineTexts.IsFull(Game, tokenizer);
            Ui.Show(tokens, MachineLook.GetTokenCount(Game, tokenizer));
            Ui.Show(letters, $"{Ui.Number(Game.GetTokenizerSpeed(tokenizer), "0.00")} letters per token");
            full.Value = (double)Game.GetUsedSlots(tokenizer) / Math.Max(1, Game.TokenLimit);
            full.SetColor(isFull ? UiStyle.Gold : UiStyle.Accent);
            Ui.Show(texts, $"{MachineLook.GetTexts(Game, tokenizer)} - rotates across all {Game.State.Tokenizers.Count} tokenizers");
        });
        BuildGains(section, y + 120, job);

        float half = (_width - 12) / 2;
        Ui.AddButton(section, "Open the tokenizer", 0, ButtonY, half, ButtonHeight, () => _host.OpenTokenizer(tokenizer));
        Ui.AddButton(section, "Stop optimizer", half + 12, ButtonY, half, ButtonHeight, () => Game.StopJob(_pc));
    }

    /// <summary>How much faster each tokenizer got through the swaps of this machine since its job started.</summary>
    private void BuildGains(Section section, float y, MachineJob job)
    {
        const float rowStep = 26;
        Panel field = Ui.AddField(section, 0, y, _width, ButtonY - 14 - y);
        Ui.AddText(field, "Faster since this job started", 18, 10, _width - 36, 17, null, 600);
        Section list = new(() => string.Join(' ', Game.State.Tokenizers.Select(tokenizer => tokenizer.Id)), rows =>
        {
            float rowY = 0;
            foreach (Tokenizer tokenizer in Game.State.Tokenizers)
            {
                Ui.AddText(rows, tokenizer.Name, 0, rowY, 300, 16);
                Label gain = Ui.AddText(rows, "", _width - 236, rowY, 190, 16, null, 600, HorizontalAlignment.Right);
                rows.Track(() =>
                {
                    double faster = job.SpeedGains.GetValueOrDefault(tokenizer.Id, 1) - 1;
                    Ui.Show(gain, MachineTexts.GetSpeedGain(faster), faster > 0 ? UiStyle.Good : UiStyle.SoftText);
                });
                rowY += rowStep;
            }

            rows.CustomMinimumSize = new Vector2(_width - 40, rowY);
        });
        Ui.AddScroll(field, 18, 38, _width - 24, field.Size.Y - 46, list);
        section.Track(list.Refresh);
    }

    private void BuildSwaps(Section section, MachineJob job)
    {
        if (job.RecentSwaps.Count == 0)
        {
            Ui.AddText(section, "No swaps yet. The first pass is running.", 0, 4, _width, 16, UiStyle.SoftText);
            return;
        }

        float x = 0;
        float y = 0;
        foreach (TokenSwap swap in job.RecentSwaps)
        {
            string text = string.IsNullOrEmpty(swap.Removed) ? $"+ {swap.Added}" : $"{swap.Removed} -> {swap.Added}";
            float width = UiStyle.CodeFont.GetStringSize(text, HorizontalAlignment.Left, -1, 15).X + 22;
            if (x > 0 && x + width > _width)
            {
                if (y > 0)
                {
                    break;
                }

                x = 0;
                y += 38;
            }

            Panel chip = Ui.AddPanel(section, x, y, width, 32, UiStyle.Field, 9, UiStyle.Line);
            Ui.AddText(chip, text, 0, 5, width, 15, UiStyle.Violet, 600, HorizontalAlignment.Center).AddThemeFontOverride("font", UiStyle.CodeFont);
            x += width + 8;
        }
    }

    // ---------- hosting contract ----------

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
