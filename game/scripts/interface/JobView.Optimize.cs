using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Game;

/// <summary>The CPU token optimizer.</summary>
public partial class JobView
{
    private Tokenizer FindOptimizeTokenizer() => Game.GetOptimizeTokenizer(_pc) ?? Game.State.Tokenizers[0];

    private void BuildOptimize(Section section, float y)
    {
        MachineJob job = _pc.Job;
        Tokenizer tokenizer = FindOptimizeTokenizer();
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
}
