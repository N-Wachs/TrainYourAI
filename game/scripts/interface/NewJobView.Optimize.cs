using Godot;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Game;

/// <summary>The CPU token optimizer.</summary>
public partial class NewJobView
{
    private void BuildOptimize(Section section, float y)
    {
        Panel info = Ui.AddField(section, 0, y, _width, 86);
        Ui.AddText(info, "CPU Optimizer", 16, 12, 240, 18, null, 600);
        Ui.AddText(info, Game.GetCpuName(_pc), 260, 12, _width - 276, 17, UiStyle.Violet, 600, HorizontalAlignment.Right);

        (string Text, Color Color)[] tags =
        [
            ("CPU only", UiStyle.Violet),
            ("No model needed", UiStyle.Good),
            ("Auto-rotates all tokenizers", UiStyle.Accent),
        ];
        float tagX = 16;
        foreach ((string text, Color color) in tags)
        {
            float tagWidth = Ui.Measure(text, 15, 600) + 22;
            Panel pill = Ui.AddPanel(info, tagX, 46, tagWidth, 27, new Color(color, 0.16f), 8);
            Ui.AddText(pill, text, 0, 2, tagWidth, 15, color, 600, HorizontalAlignment.Center);
            tagX += tagWidth + 8;
        }

        y += 98;

        float factWidth = (_width - 20) / 3;
        Label cycle = MachineLook.AddFact(section, 0, y, factWidth, "One pass takes");
        Label factor = MachineLook.AddFact(section, factWidth + 10, y, factWidth, "CPU factor");
        Label rare = MachineLook.AddFact(section, 2 * (factWidth + 10), y, factWidth, "Rare tokens");
        y += MachineLook.FactHeight + 14;

        float tokBoxHeight = WarningY - y - 10;
        Panel tokBox = Ui.AddField(section, 0, y, _width, tokBoxHeight);
        tokBox.ClipContents = true;
        Ui.AddText(tokBox, "Target tokenizers", 16, 12, 260, 18, null, 600);
        Ui.AddText(tokBox, "Automatic rotation", _width - 196, 14, 180, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        const float rowStep = 30;
        float scrollHeight = Math.Max(60, tokBoxHeight - 54);
        var labels = new List<(Tokenizer Tokenizer, Label Stats)>();
        var list = new Section(() => "", rows =>
        {
            float rowY = 0;
            foreach (Tokenizer tokenizer in Game.State.Tokenizers)
            {
                Ui.AddText(rows, tokenizer.Name, 0, rowY, 240, 16, null, 600);
                Label stats = Ui.AddText(rows, "", 244, rowY, _width - 280, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
                labels.Add((tokenizer, stats));
                rowY += rowStep;
            }

            rows.CustomMinimumSize = new Vector2(_width - 36, Math.Max(0, rowY - 4));
        });
        Ui.AddScroll(tokBox, 16, 44, _width - 20, scrollHeight, list);
        list.Refresh();

        Label warning = Ui.AddText(section, "", 0, WarningY, _width, 16, UiStyle.Gold);
        UiButton start = Ui.AddButton(section, "Start CPU optimizer", 0, ButtonY, _width, 54, Start, ButtonLook.Main, 20);
        section.Track(() =>
        {
            Ui.Show(cycle, FormattableString.Invariant($"{Math.Round(Game.GetTokenOptimizeSeconds(_pc)):0} s"));
            Ui.Show(factor, FormattableString.Invariant($"{Game.GetCpuOptimizeFactor(_pc):0.0}x"));
            int totalRare = Game.State.Tokenizers.Sum(Game.CountRareTokens);
            Ui.Show(rare, FormattableString.Invariant($"{totalRare:N0}"), UiStyle.Violet);
            foreach ((Tokenizer tokenizer, Label stats) in labels)
            {
                if (Game.IsTokenOptimizePaused(tokenizer))
                {
                    Ui.Show(stats, $"Optimized  -  {Ui.Number(Game.GetTokenizerSpeed(tokenizer), "0.00")} l/tok", UiStyle.Good);
                }
                else
                {
                    int count = Game.CountRareTokens(tokenizer);
                    Ui.Show(stats, $"{count} rare  -  {Ui.Number(Game.GetTokenizerSpeed(tokenizer), "0.00")} l/tok", UiStyle.SoftText);
                }
            }

            Ui.Show(warning, GetWarning());
            string? problem = Game.GetTokenOptimizeProblem(_pc);
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? "Start CPU optimizer");
        });
    }
}
