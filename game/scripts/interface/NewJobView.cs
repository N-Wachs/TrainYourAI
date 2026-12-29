using Godot;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Gives a free machine a job: which one, which model, and what it works on.</summary>
public partial class NewJobView : Control
{
    public const string AccuracyTip = "How often it chooses the best of three answers. Guessing would be 33 %.";
    public const string QualityTip = "How good the found tokens are and how often an attempt finds one. Your biggest model reaches 80 %; smaller models find rarer, weaker tokens.";

    private const float RowHeight = 38;
    private const float RowStep = 42;
    private const float ButtonY = 694;
    private const float WarningY = 660;

    private readonly PcInterface _host;
    private readonly Pc _pc;
    private readonly JobChoice _choice;
    private readonly float _width;
    private readonly Section _content;

    public NewJobView(PcInterface host, Pc pc, JobChoice choice, float width)
    {
        _host = host;
        _pc = pc;
        _choice = choice;
        _width = width;
        MouseFilter = MouseFilterEnum.Ignore;
        _content = new Section(GetKey, Build);
        AddChild(_content);
    }

    private Rules Game => _host.Game;

    private bool IsRsi => _choice.Type == MachineJobType.Rsi;

    private AiModel ChosenModel => Game.State.Models.Find(model => model.Id == _choice.ModelId) ?? SortModels()[0];

    public void Refresh()
    {
        // Only one machine can do RSI, so another one can only search for tokens.
        _choice.Type ??= Game.RsiMachine == null ? MachineJobType.Rsi : MachineJobType.TokenSearch;
        _content.Refresh();
    }

    /// <summary>What fits comes first, the biggest one at the top.</summary>
    private List<AiModel> SortModels() => [.. Game.State.Models
        .OrderBy(model => Game.GetFit(model.Parameters, _pc) is var fit && !fit.Fits ? 2 : fit.NeedsRam ? 1 : 0)
        .ThenByDescending(model => model.Parameters)];

    private string GetKey() => $"{_choice.Type} {string.Join(',', SortModels().Select(model => model.Id))} {Game.State.Tokenizers.Count} {MachineLook.GetKnownKinds(Game, []).Count}";

    private void Build(Section section)
    {
        BuildTabs(section);
        // Many kinds need the space of the fourth row.
        bool isTight = IsRsi && MachineLook.GetKnownKinds(Game, []).Count > 3;
        float height = Math.Min(isTight ? 3 : 4, Game.State.Models.Count) * RowStep - (RowStep - RowHeight);
        BuildModels(section, height);

        float y = 135 + height + 7;
        Label fit = MachineLook.AddFit(section, 0, y, _width);
        section.Track(() => MachineLook.ShowFit(fit, Game, ChosenModel.Parameters, _pc));
        y += 30;
        if (IsRsi)
        {
            BuildRsi(section, y);
        }
        else
        {
            BuildSearch(section, y);
        }

        UiButton start = Ui.AddButton(section, "", 0, ButtonY, _width, 56, Start, ButtonLook.Main, 21);
        section.Track(() =>
        {
            string? problem = GetProblem();
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? (IsRsi ? "Start RSI" : "Start token search"));
        });
    }

    private void BuildTabs(Section section)
    {
        float x = 0;
        foreach ((MachineJobType type, string name) in new[] { (MachineJobType.Rsi, "RSI"), (MachineJobType.TokenSearch, "Token search") })
        {
            float width = Ui.Measure(name, 19, 600) + 36;
            Ui.AddButton(section, name, x, 57, width, 42, () => _choice.Type = type).SetSelected(_choice.Type == type);
            x += width + 12;
        }

        Label about = Ui.AddParagraph(section, IsRsi
            ? "Recursive self-improvement: a finished model rates the answers for you and makes the next one better."
            : "A finished model looks for useful tokens and adds them wherever a tokenizer still has room.", x, 57, _width - x, 16);
        about.AddThemeConstantOverride("line_spacing", -1);
    }

    private void BuildModels(Section section, float height)
    {
        Ui.AddText(section, "Model", 0, 105, 200, 19, null, 600);
        string value = IsRsi ? "finds the best answer" : "token quality";
        Ui.AddTipText(section, value, IsRsi ? AccuracyTip : QualityTip, _width - 164 - Ui.Measure(value, 16) - 2, 111);
        Ui.AddText(section, "fit", _width - 142, 111, 100, 16, UiStyle.SoftText);

        List<AiModel> models = SortModels();
        var list = new Section(() => "", rows =>
        {
            for (int index = 0; index < models.Count; index++)
            {
                BuildModel(rows, models[index], index * RowStep);
            }

            rows.CustomMinimumSize = new Vector2(_width, models.Count * RowStep - (RowStep - RowHeight));
        });
        ScrollContainer scroll = Ui.AddScroll(section, 0, 135, _width + 14, height, list);
        section.Track(list.Refresh);
        int place = models.IndexOf(ChosenModel);
        if (place * RowStep + RowHeight > height)
        {
            ScrollTo(scroll, (int)(place * RowStep + RowHeight - height));
        }
    }

    private void BuildModel(Section section, AiModel model, float y)
    {
        UiButton row = Ui.AddButton(section, "", 0, y, _width, RowHeight, () => _choice.ModelId = model.Id, ButtonLook.FieldCard);
        Ui.AddDot(row, 14, 14, 11, UiStyle.GetKindColor(model.Kind));
        Ui.AddText(row, model.Name, 37, 7, 270, 17, null, 600);
        Ui.AddText(row, MachineTexts.Parameters(model.Parameters), 276, 7, 98, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        Label value = Ui.AddText(row, "", 386, 7, 66, 17, null, 600, HorizontalAlignment.Right);
        Label fit = Ui.AddText(row, "", _width - 152, 8, 146, 16);
        section.Track(() =>
        {
            row.SetSelected(model == ChosenModel);
            Ui.Show(value, Ui.Percent(IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model)));
            ModelFit result = Game.GetFit(model.Parameters, _pc);
            Ui.Show(fit, MachineTexts.GetFitResult(result), MachineLook.GetFitColor(result));
        });
    }

    // ---------- RSI ----------

    private void BuildRsi(Section section, float y)
    {
        Label reads = Ui.AddText(section, "", 0, y - 4, _width, 17, UiStyle.SoftText);
        var goals = new RsiGoalChoice(_host, _width, () => _choice.TestEvery, () => _choice.TargetIndex, (testEvery, targetIndex) =>
        {
            _choice.TestEvery = testEvery;
            _choice.TargetIndex = targetIndex;
            return true;
        }) { Position = new Vector2(0, y + 24) };
        section.AddChild(goals);
        var focuses = new FocusChoice(_host, _width, () => _choice.FocusIds, chosen =>
        {
            _choice.FocusIds = chosen;
            return true;
        }) { Position = new Vector2(0, y + 24 + RsiGoalChoice.ControlHeight + 8) };
        section.AddChild(focuses);
        Label warning = Ui.AddText(section, "", 0, WarningY, _width, 17, UiStyle.Gold);
        section.Track(() =>
        {
            goals.Refresh();
            focuses.Refresh();
            Ui.Show(warning, GetWarning());
            // With many kinds the warning is more important than the reading time.
            bool hasRoom = focuses.Position.Y + focuses.Height <= WarningY;
            warning.Position = new Vector2(0, hasRoom ? WarningY : reads.Position.Y);
            bool fits = Game.GetFit(ChosenModel.Parameters, _pc).Fits;
            Ui.Show(reads, fits && (hasRoom || warning.Text.Length == 0) ? $"{ChosenModel.Name} reads {MachineTexts.GetReading(Game, ChosenModel, _pc)}" : "");
        });
    }

    // ---------- token search ----------

    private void BuildSearch(Section section, float y)
    {
        float width = (_width - 20) / 3;
        y += 6;
        Label takes = MachineLook.AddFact(section, 0, y, width, "One attempt takes");
        Label quality = MachineLook.AddFact(section, width + 10, y, width, "Token quality", QualityTip);
        Label rate = MachineLook.AddFact(section, 2 * (width + 10), y, width, "About");
        y += MachineLook.FactHeight + 14;
        Label multi = Ui.AddParagraph(section, "", 0, y, _width, 17, UiStyle.SoftText);
        Label hint = Ui.AddParagraph(section, "", 0, y, _width, 17);
        Label warning = Ui.AddText(section, "", 0, y, _width, 17, UiStyle.Gold);
        section.Track(() =>
        {
            AiModel model = ChosenModel;
            bool fits = Game.GetFit(model.Parameters, _pc).Fits;
            double seconds = Game.GetTokenSearchSeconds(model, _pc);
            double found = Game.GetTokenSearchChance(model);
            int maxTokens = Game.GetMaxTokensPerAttempt();
            Ui.Show(takes, fits ? MachineTexts.GetAttempt(Game, model, _pc) : "-");
            Ui.Show(quality, Ui.Percent(found));
            Ui.Show(rate, fits ? $"{Ui.Number(60 / seconds * found * maxTokens, "0.#")} per minute" : "-");

            string multiText = maxTokens > 1
                ? FormattableString.Invariant($"Can find up to {maxTokens} tokens per attempt at a limit of {Game.TokenLimit:N0} tokens.")
                : "";
            Ui.Show(multi, multiText);
            float multiHeight = multiText.Length == 0 ? 0 : Ui.GetTextHeight(multiText, _width, 17) + 8;
            multi.Size = new Vector2(_width, multiHeight);

            (string text, Color color) = GetSearchHint();
            hint.Position = new Vector2(0, y + multiHeight);
            Ui.Show(hint, text, color);
            float hintHeight = text.Length == 0 ? 0 : Ui.GetTextHeight(text, _width, 17) + 8;
            hint.Size = new Vector2(_width, hintHeight);
            Ui.Show(warning, GetWarning());
            warning.Position = new Vector2(0, Math.Min(WarningY, y + multiHeight + hintHeight));
        });
    }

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

    // ---------- start ----------

    private string GetWarning()
    {
        if (Game.RunningPcs.Count > 1)
        {
            return "";
        }

        string only = Game.State.Pcs.Count == 1 ? "is your only machine" : "is the only machine that runs";
        return $"{Game.GetMachineName(_pc)} {only}. While it has this job, you cannot train on it.";
    }

    /// <summary>Short, because it stands on the button.</summary>
    private string? GetProblem()
    {
        if (!Game.GetFit(ChosenModel.Parameters, _pc).Fits)
        {
            return "The model does not fit";
        }

        if (IsRsi)
        {
            return Game.GetRsiProblem(ChosenModel, _pc);
        }

        return MachineTexts.GetSearchPause(Game) == null ? Game.GetTokenSearchProblem(ChosenModel, _pc)
            : Game.State.Tokenizers.All(tokenizer => MachineTexts.IsFull(Game, tokenizer))
                ? Game.State.Tokenizers.Count == 1 ? "The tokenizer is full" : "All tokenizers are full"
                : "No useful tokens are left";
    }

    private void Start()
    {
        bool isStarted = IsRsi
            ? Game.StartRsi(ChosenModel, _pc, _choice.FocusIds, _choice.TestEvery, _choice.TargetIndex)
            : Game.StartTokenSearch(ChosenModel, _pc);
        if (!isStarted)
        {
            _host.PlaySound("denied");
        }
    }

    /// <summary>The scroll container only knows its content after it was arranged.</summary>
    private static async void ScrollTo(ScrollContainer scroll, int place)
    {
        await scroll.ToSignal(scroll.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(scroll))
        {
            scroll.ScrollVertical = place;
        }
    }
}
