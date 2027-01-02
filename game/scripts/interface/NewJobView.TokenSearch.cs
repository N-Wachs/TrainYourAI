using Godot;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>The token search of a finished model.</summary>
public partial class NewJobView
{
    private void BuildSearch(Section section, float y)
    {
        float width = (_width - 20) / 3;
        Label takes = MachineLook.AddFact(section, 0, y, width, "One attempt takes");
        Label quality = MachineLook.AddFact(section, width + 10, y, width, "Token quality", QualityTip);
        Label rate = MachineLook.AddFact(section, 2 * (width + 10), y, width, "About");
        y += MachineLook.FactHeight + 14;
        Label multi = Ui.AddParagraph(section, "", 0, y, _width, 16, UiStyle.SoftText);
        Label hint = Ui.AddParagraph(section, "", 0, y, _width, 16);
        Label warning = Ui.AddText(section, "", 0, y, _width, 16, UiStyle.Gold);
        section.Track(() =>
        {
            if (ChosenModel is not { } model)
            {
                Ui.Show(takes, "-");
                Ui.Show(quality, "-");
                Ui.Show(rate, "-");
                return;
            }

            double seconds = Game.GetTokenSearchSeconds(model, _pc);
            double found = Game.GetTokenSearchChance(model);
            int maxTokens = Game.GetMaxTokensPerAttempt();
            Ui.Show(takes, MachineTexts.GetAttempt(Game, model, _pc));
            Ui.Show(quality, Ui.Percent(found));
            Ui.Show(rate, $"{Ui.Number(60 / seconds * found * maxTokens, "0.#")} per minute");

            string multiText = maxTokens > 1
                ? FormattableString.Invariant($"Can find up to {maxTokens} tokens per attempt at a limit of {Game.TokenLimit:N0} tokens.")
                : "";
            Ui.Show(multi, multiText);
            float multiHeight = multiText.Length == 0 ? 0 : Ui.GetTextHeight(multiText, _width, 16) + 8;
            multi.Size = new Vector2(_width, multiHeight);

            (string text, Color color) = GetSearchHint();
            hint.Position = new Vector2(0, y + multiHeight);
            Ui.Show(hint, text, color);
            float hintHeight = text.Length == 0 ? 0 : Ui.GetTextHeight(text, _width, 16) + 8;
            hint.Size = new Vector2(_width, hintHeight);
            Ui.Show(warning, GetWarning());
            warning.Position = new Vector2(0, Math.Min(WarningY, y + multiHeight + hintHeight));
        });
    }

    /// <summary>Short, because it stands on the button.</summary>
    private string? GetSearchProblem(AiModel model) =>
        MachineTexts.GetSearchPause(Game) == null ? Game.GetTokenSearchProblem(model, _pc)
        : Game.State.Tokenizers.All(tokenizer => MachineTexts.IsFull(Game, tokenizer))
            ? Game.State.Tokenizers.Count == 1 ? "The tokenizer is full" : "All tokenizers are full"
            : "No useful tokens are left";

    private (string Text, Color Color) GetSearchHint()
    {
        if (MachineTexts.GetSearchPause(Game) != null)
        {
            bool allFull = Game.State.Tokenizers.All(tokenizer => MachineTexts.IsFull(Game, tokenizer));
            return (allFull
                ? Game.State.Tokenizers.Count == 1
                    ? "Your tokenizer is full and every token is used. Delete tokens, create another tokenizer, or get more VRAM and RAM."
                    : "All tokenizers are full and every token is used. Delete tokens, create another tokenizer, or get more VRAM and RAM."
                : "No other token would help with the texts of your tokenizers. Give them more texts.", UiStyle.Gold);
        }

        int withRoom = Game.State.Tokenizers.Count(tokenizer => !MachineTexts.IsFull(Game, tokenizer) && !Game.IsTokenSearchPaused(tokenizer));
        if (withRoom > 0)
        {
            string target = Game.State.Tokenizers.Count == 1
                ? $"{Game.State.Tokenizers[0].Name} ({MachineLook.GetTokenCount(Game, Game.State.Tokenizers[0])})"
                : $"{withRoom} of {Game.State.Tokenizers.Count} tokenizers have room";
            return ($"Searches automatically wherever there is room: {target}.", UiStyle.SoftText);
        }

        int useless = Game.State.Tokenizers.Sum(tokenizer => MachineLook.CountUseless(Game, tokenizer));
        return ($"All tokenizers are full. Unused tokens are replaced first, {useless:N0} are left.", UiStyle.SoftText);
    }
}
