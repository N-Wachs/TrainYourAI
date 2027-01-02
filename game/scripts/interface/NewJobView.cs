using Godot;
using TrainYourAI.Simulation;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Gives a free machine a job: RSI, model token search, CPU token optimizer, or company hosting contract.</summary>
public partial class NewJobView : Control
{
    public const string AccuracyTip = "How often it chooses the best of three answers. Guessing would be 33 %.";
    public const string QualityTip = "How good the found tokens are and how often an attempt finds one. Your biggest model reaches 80 %; smaller models find rarer, weaker tokens.";

    private const double TargetFastSpeed = 100;
    private const float ButtonY = 696;
    private const float WarningY = 664;

    private readonly PcInterface _host;
    private readonly Pc _pc;
    private readonly JobChoice _choice;
    private readonly float _width;
    private readonly Section _content;
    private RsiGoalChoice? _goals;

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

    private MachineJobType SelectedType => _choice.Type ?? MachineJobType.TokenOptimize;

    private bool IsRsi => SelectedType == MachineJobType.Rsi;

    private AiModel? ChosenModel => _choice.PreferSpeed ? PickSpeedModel() : PickQualityModel();

    private HostingContract? ChosenContract => Game.State.Contracts.Count == 0
        ? null
        : Game.State.Contracts.Find(contract => contract.Id == _choice.ContractId) ?? Game.State.Contracts[0];

    public void Refresh()
    {
        if (_choice.Type == null)
        {
            _choice.Type = Game.State.Models.Count == 0
                ? MachineJobType.TokenOptimize
                : Game.RsiMachine == null
                    ? MachineJobType.Rsi
                    : Game.AreContractsUnlocked && Game.State.Contracts.Count > 0 && !_pc.IsServer
                        ? MachineJobType.Contract
                        : MachineJobType.TokenOptimize;
        }

        _content.Refresh();
    }

    private List<AiModel> GetFittingModels() => [.. Game.State.Models.Where(model => Game.GetFit(model.Parameters, _pc).Fits)];

    /// <summary>Largest fitting model on this machine with the highest quality/accuracy.</summary>
    private AiModel? PickQualityModel() => GetFittingModels()
        .OrderByDescending(model => IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model))
        .ThenByDescending(model => model.Parameters)
        .ThenByDescending(model => Game.GetTokensPerSecond(model.Parameters, _pc))
        .FirstOrDefault();

    /// <summary>Fast fitting model targeting ~100 tok/s (best model that still reaches 100 tok/s, or fastest fitting).</summary>
    private AiModel? PickSpeedModel()
    {
        List<AiModel> fitting = GetFittingModels();
        if (fitting.Count == 0)
        {
            return null;
        }

        List<AiModel> fastEnough = [.. fitting.Where(model => Game.GetTokensPerSecond(model.Parameters, _pc) >= TargetFastSpeed)];
        if (fastEnough.Count > 0)
        {
            return fastEnough
                .OrderByDescending(model => IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model))
                .ThenByDescending(model => model.Parameters)
                .First();
        }

        return fitting
            .OrderByDescending(model => Game.GetTokensPerSecond(model.Parameters, _pc))
            .ThenByDescending(model => model.Parameters)
            .First();
    }

    private string GetKey() => string.Join(' ',
        SelectedType,
        PickQualityModel()?.Id,
        PickSpeedModel()?.Id,
        string.Join(',', Game.State.Contracts.Select(contract => contract.Id)),
        Game.State.Tokenizers.Count,
        Game.AreContractsUnlocked,
        MachineLook.GetKnownKinds(Game, []).Count);

    private void Build(Section section)
    {
        _goals = null;
        float y = BuildTabs(section);
        if (SelectedType == MachineJobType.TokenOptimize)
        {
            BuildOptimize(section, y);
            return;
        }

        if (SelectedType == MachineJobType.Contract)
        {
            BuildContract(section, y);
            return;
        }

        if (Game.State.Models.Count == 0)
        {
            BuildNoModel(section, y);
            return;
        }

        float afterPresets = BuildModelPresets(section, y);
        if (IsRsi)
        {
            BuildRsi(section, afterPresets);
        }
        else
        {
            BuildSearch(section, afterPresets);
        }

        UiButton start = Ui.AddButton(section, "", 0, ButtonY, _width, 54, Start, ButtonLook.Main, 20);
        section.Track(() =>
        {
            string? problem = GetProblem();
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? (IsRsi ? "Start RSI" : "Start token search"));
        });
    }

    private float BuildTabs(Section section)
    {
        Panel bar = Ui.AddPanel(section, 0, 56, _width, 44, UiStyle.Field, 12, UiStyle.Line);
        (MachineJobType Type, string Name)[] tabs =
        [
            (MachineJobType.Rsi, "RSI"),
            (MachineJobType.TokenSearch, "Token search"),
            (MachineJobType.TokenOptimize, "Optimize"),
            (MachineJobType.Contract, "Contract"),
        ];
        const float pad = 4;
        const float gap = 5;
        float tabWidth = (_width - 2 * pad - (tabs.Length - 1) * gap) / tabs.Length;
        for (int index = 0; index < tabs.Length; index++)
        {
            (MachineJobType type, string name) = tabs[index];
            UiButton button = Ui.AddButton(bar, name, pad + index * (tabWidth + gap), pad, tabWidth, 36, () => _choice.Type = type, ButtonLook.Quiet, 16, place: JobChoice.GetPlaceName(type));
            button.AccentColor = MachineLook.GetJobColor(type);
            button.SetSelected(SelectedType == type);
            if (type == MachineJobType.Contract && !Game.AreContractsUnlocked)
            {
                Ui.SetTip(button, "Company hosting contracts unlock once you move into Garage 2.");
            }
        }

        string desc = SelectedType switch
        {
            MachineJobType.Rsi => "A finished model rates answers for your active training.",
            MachineJobType.TokenSearch => "A finished model uses VRAM to find new tokens quickly.",
            MachineJobType.TokenOptimize => "Passively replaces rare tokens with better ones across all tokenizers.",
            _ => "Host a published model for 5-10 min. Needs enough memory and tok/s.",
        };
        Ui.AddText(section, desc, 0, 108, _width, 16, UiStyle.SoftText);
        return 140;
    }

    private void BuildNoModel(Section section, float y)
    {
        float midY = y + 140;
        Ui.AddText(section, "No finished model yet", 0, midY, _width, 22, null, 600, HorizontalAlignment.Center);
        Ui.AddParagraph(section, "Finish your first training to use RSI or model-based token search. You can already run the CPU Optimize job right now.",
            40, midY + 38, _width - 80, 17).HorizontalAlignment = HorizontalAlignment.Center;
        Ui.AddButton(section, "Go to Training", (_width - 170) / 2, midY + 116, 170, 44, () => _host.OpenPage(InterfacePageId.Training), ButtonLook.Main);
    }

    /// <summary>Two side-by-side model presets: Max Quality vs Fast (~100 tok/s).</summary>
    private float BuildModelPresets(Section section, float y)
    {
        AiModel? qualityModel = PickQualityModel();
        AiModel? speedModel = PickSpeedModel();
        if (qualityModel == null || speedModel == null)
        {
            Panel empty = Ui.AddField(section, 0, y, _width, 118);
            Ui.AddText(empty, $"No finished model fits on {Game.GetMachineName(_pc)}", 18, 28, _width - 36, 19, UiStyle.Bad, 600, HorizontalAlignment.Center);
            Ui.AddText(empty, "Upgrade VRAM/RAM, or use the CPU Optimize job instead.", 18, 62, _width - 36, 16, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            return y + 132;
        }

        const float gap = 12;
        const float cardHeight = 132;
        float cardWidth = (_width - gap) / 2;
        Color accent = MachineLook.GetJobColor(SelectedType);

        BuildPresetCard(section, 0, y, cardWidth, cardHeight, false, "Max Quality", "Largest fitting, highest quality", qualityModel, accent);
        BuildPresetCard(section, cardWidth + gap, y, cardWidth, cardHeight, true, "Fast (~100 tok/s)", "Speed over quality", speedModel, accent);
        return y + cardHeight + 14;
    }

    private void BuildPresetCard(
        Section section, float x, float y, float width, float height, bool isSpeed,
        string title, string subtitle, AiModel model, Color accent)
    {
        UiButton card = Ui.AddButton(section, "", x, y, width, height, () => _choice.PreferSpeed = isSpeed, ButtonLook.FieldCard, place: JobChoice.GetPresetName(isSpeed));
        card.AccentColor = accent;

        Ui.AddText(card, title, 16, 12, width - 32, 19, null, 600);
        Ui.AddText(card, subtitle, 16, 36, width - 32, 14, UiStyle.SoftText);

        Ui.AddDot(card, 16, 68, 10, UiStyle.GetKindColor(model.Kind));
        Ui.AddText(card, model.Name, 34, 63, width - 126, 17, null, 600);
        Ui.AddText(card, MachineTexts.Parameters(model.Parameters), width - 92, 63, 76, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        Label statLeft = Ui.AddText(card, "", 16, 95, (width - 32) / 2 + 12, 16, accent, 600);
        Label statRight = Ui.AddText(card, "", width / 2, 95, width / 2 - 16, 16, UiStyle.SoftText, 600, HorizontalAlignment.Right);

        section.Track(() =>
        {
            card.SetSelected(_choice.PreferSpeed == isSpeed);
            double metric = IsRsi ? Game.GetHelperAccuracy(model) : Game.GetTokenSearchChance(model);
            double tps = Game.GetTokensPerSecond(model.Parameters, _pc);
            Ui.Show(statLeft, IsRsi ? $"{Ui.Percent(metric)} accuracy" : $"{Ui.Percent(metric)} quality");
            Ui.Show(statRight, $"{Ui.Rate(tps)} tok/s", tps >= TargetFastSpeed ? UiStyle.Good : UiStyle.SoftText);
        });
    }

    // ---------- CPU token optimizer ----------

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

    // ---------- company contracts ----------

    private void BuildContract(Section section, float y)
    {
        if (!Game.AreContractsUnlocked)
        {
            float midY = y + 140;
            Ui.AddText(section, "Contracts unlock in Garage 2", 0, midY, _width, 22, null, 600, HorizontalAlignment.Center);
            Ui.AddParagraph(section, "Move into the bigger garage to receive hosting contracts from companies for your published models.",
                40, midY + 38, _width - 80, 17).HorizontalAlignment = HorizontalAlignment.Center;
            Ui.AddButton(section, "Open the shop", (_width - 170) / 2, midY + 112, 170, 44, () => _host.OpenShop(ShopPage.GarageCategory), ButtonLook.Main);
            return;
        }

        if (Game.State.Contracts.Count == 0)
        {
            float midY = y + 140;
            bool hasPublished = Game.State.Models.Any(model => model.WasReleased);
            Ui.AddText(section, hasPublished ? "Waiting for new contracts" : "No published models on SSD", 0, midY, _width, 22, null, 600, HorizontalAlignment.Center);
            Ui.AddParagraph(section, hasPublished
                ? "New company requests arrive automatically every minute."
                : "Release a model on the Market and keep it on your SSD so companies can ask you to host it.",
                40, midY + 38, _width - 80, 17).HorizontalAlignment = HorizontalAlignment.Center;
            return;
        }

        Ui.AddText(section, $"Available contracts ({Game.State.Contracts.Count})", 0, y, 300, 18, null, 600);
        Ui.AddText(section, "Published models (quantized size)", _width - 280, y + 3, 280, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        const float cardHeight = 104;
        const float cardStep = 112;
        float listHeight = WarningY - (y + 30) - 8;
        var list = new Section(() => "", rows =>
        {
            for (int index = 0; index < Game.State.Contracts.Count; index++)
            {
                BuildContractRow(rows, Game.State.Contracts[index], index * cardStep, cardHeight);
            }

            rows.CustomMinimumSize = new Vector2(_width, Game.State.Contracts.Count * cardStep - (cardStep - cardHeight));
        });
        Ui.AddScroll(section, 0, y + 30, _width + 14, listHeight, list);
        section.Track(list.Refresh);

        Label warning = Ui.AddText(section, "", 0, WarningY, _width, 16, UiStyle.Gold);
        UiButton start = Ui.AddButton(section, "", 0, ButtonY, _width, 54, Start, ButtonLook.Main, 20);
        section.Track(() =>
        {
            Ui.Show(warning, GetWarning());
            HostingContract? contract = ChosenContract;
            string? problem = contract == null ? "No contract selected" : Game.GetContractProblem(contract, _pc);
            start.Disabled = problem != null;
            Ui.Show(start, problem ?? $"Accept & host for {Math.Round(contract!.Duration / 60):0} min");
        });
    }

    private void BuildContractRow(Section section, HostingContract contract, float y, float height)
    {
        AiModel? model = Game.State.Models.Find(other => other.Id == contract.ModelId);
        if (model == null)
        {
            return;
        }

        UiButton card = Ui.AddButton(section, "", 0, y, _width, height, () => _choice.ContractId = contract.Id, ButtonLook.FieldCard, place: JobChoice.GetContractName(contract.Id));
        card.AccentColor = UiStyle.Orange;
        Ui.AddText(card, contract.Company, 14, 10, 260, 18, null, 600);
        Ui.AddText(card, contract.Task, 14, 33, 350, 15, UiStyle.SoftText);
        Ui.AddText(card, MachineTexts.Price(contract.Payout), _width - 170, 10, 156, 20, UiStyle.Good, 600, HorizontalAlignment.Right);
        Ui.AddText(card, MachineTexts.GetContractRate(contract), _width - 170, 35, 156, 15, UiStyle.SoftText, 400, HorizontalAlignment.Right);

        double size = Game.GetReleasedParameters(model);
        Ui.AddDot(card, 14, 59, 10, UiStyle.GetKindColor(model.Kind));
        Ui.AddText(card, $"{model.Name} ({MachineTexts.Memory(size)})  -  {Math.Round(contract.Duration / 60):0} min  -  Needs {contract.MinTokensPerSecond:0} tok/s",
            32, 54, _width - 46, 15, UiStyle.Text);

        Label fitLabel = Ui.AddText(card, "", 14, 78, 250, 15);
        Label speedLabel = Ui.AddText(card, "", 270, 78, _width - 284, 15, null, 600, HorizontalAlignment.Right);
        section.Track(() =>
        {
            card.SetSelected(contract == ChosenContract);
            ModelFit fit = Game.GetFit(size, _pc);
            Ui.Show(fitLabel, MachineTexts.GetFitResult(fit), MachineLook.GetFitColor(fit));
            if (!fit.Fits)
            {
                Ui.Show(speedLabel, "Insufficient VRAM/RAM", UiStyle.Bad);
            }
            else
            {
                double tps = Game.GetTokensPerSecond(size, _pc);
                bool ok = tps + 0.01 >= contract.MinTokensPerSecond;
                Ui.Show(speedLabel, FormattableString.Invariant($"{Game.GetMachineName(_pc)}: {tps:0} tok/s {(ok ? "(OK)" : "(too slow)")}"), ok ? UiStyle.Good : UiStyle.Bad);
            }
        });
    }

    // ---------- RSI ----------

    private void BuildRsi(Section section, float y)
    {
        Label reads = Ui.AddText(section, "", 0, y, _width, 16, UiStyle.SoftText);
        var goals = new RsiGoalChoice(_host, _width, () => _choice.TestEvery, () => _choice.TargetIndex, (testEvery, targetIndex) =>
        {
            _choice.TestEvery = testEvery ?? _choice.TestEvery;
            _choice.TargetIndex = targetIndex ?? _choice.TargetIndex;
            if (targetIndex > 0 && _choice.TestEvery == 0)
            {
                _choice.TestEvery = Rules.TestEveryForTarget;
            }

            return true;
        }) { Position = new Vector2(0, y + 28) };
        _goals = goals;
        section.AddChild(goals);
        var focuses = new FocusChoice(_host, _width, () => _choice.FocusIds, chosen =>
        {
            _choice.FocusIds = chosen;
            return true;
        }) { Position = new Vector2(0, y + 28 + RsiGoalChoice.ControlHeight + 14) };
        section.AddChild(focuses);
        Label warning = Ui.AddText(section, "", 0, WarningY, _width, 16, UiStyle.Gold);
        section.Track(() =>
        {
            goals.Refresh();
            focuses.Refresh();
            Ui.Show(warning, GetWarning());
            AiModel? model = ChosenModel;
            Ui.Show(reads, model != null ? $"{model.Name} reads {MachineTexts.GetReading(Game, model, _pc)}" : "");
        });
    }

    // ---------- token search ----------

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
        if (ChosenModel is not { } model)
        {
            return "No model fits";
        }

        if (IsRsi)
        {
            return Game.GetRsiProblem(model, _pc);
        }

        return MachineTexts.GetSearchPause(Game) == null ? Game.GetTokenSearchProblem(model, _pc)
            : Game.State.Tokenizers.All(tokenizer => MachineTexts.IsFull(Game, tokenizer))
                ? Game.State.Tokenizers.Count == 1 ? "The tokenizer is full" : "All tokenizers are full"
                : "No useful tokens are left";
    }

    private void Start()
    {
        // The number in the field counts even without Enter.
        _goals?.Commit();

        // Another player could have been faster, the job of this machine must not be replaced.
        bool isStarted = Game.IsFree(_pc) && SelectedType switch
        {
            MachineJobType.TokenOptimize => Game.StartTokenOptimize(_pc),
            MachineJobType.Contract => ChosenContract != null && Game.StartContract(ChosenContract, _pc),
            MachineJobType.Rsi => ChosenModel != null && Game.StartRsi(ChosenModel, _pc, _choice.FocusIds, _choice.TestEvery, _choice.TargetIndex),
            _ => ChosenModel != null && Game.StartTokenSearch(ChosenModel, _pc),
        };
        if (!isStarted)
        {
            _host.PlaySound("denied");
        }
    }
}
