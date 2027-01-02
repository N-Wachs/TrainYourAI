using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>A finished model that searches for tokens.</summary>
public partial class JobView
{
    private const int MostFinds = 10;

    private Tokenizer FindSearchTokenizer() =>
        Game.GetSearchTokenizer(_pc) ?? Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _pc.Job.TokenizerId) ?? Game.State.Tokenizers[0];

    private void BuildSearch(Section section, float y, AiModel model)
    {
        MachineJob job = _pc.Job;
        Tokenizer tokenizer = FindSearchTokenizer();
        string? pause = MachineTexts.GetSearchPause(Game);
        y = BuildModel(section, y, model.Name, $"{MachineTexts.Parameters(model.Parameters)} parameters", model.Parameters) - 4;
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
}
