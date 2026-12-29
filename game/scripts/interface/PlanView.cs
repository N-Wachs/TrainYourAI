using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Plans a new training: machine, size, texts and tokenizer.</summary>
public partial class PlanView : Control
{
    private const float LeftWidth = 1020;
    private const float RightWidth = 414;
    private const float SizeHeight = 362;
    private const float Side = 24;
    private const float Inside = LeftWidth - 2 * Side;
    private const float FactsSide = 20;
    private const float FactsInside = RightWidth - 2 * FactsSide;
    private const int KnobSize = 34;
    private const int MostMachines = 6;

    private readonly PcInterface _host;
    private readonly TrainingPlan _plan;
    private readonly List<Section> _sections = [];
    private readonly List<Action> _updates = [];

    private DigitRow _digits = null!;
    private UiSlider _slider = null!;
    private MemoryZones _zones = null!;
    private Label _limitText = null!;
    private UiButton? _limitButton;

    public PlanView(PcInterface host, TrainingPlan plan)
    {
        _host = host;
        _plan = plan;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private Rules Game => _host.Game;

    public override void _Ready()
    {
        if (_plan.Mix.Count == 0)
        {
            Dataset best = Game.State.DatasetIds.Select(Game.Data.GetDataset).Where(dataset => dataset.Kind == "general").MaxBy(dataset => dataset.Supports)!;
            _plan.Toggle(best.Id);
            _plan.ShownKind = best.Kind;
        }

        ChooseFreeMachine();
        BuildSize(Ui.AddPanel(this, 0, 0, LeftWidth, SizeHeight));
        BuildMix(Ui.AddPanel(this, 0, SizeHeight + InterfacePage.Gap, LeftWidth, InterfacePage.PageHeight - SizeHeight - InterfacePage.Gap));
        BuildFacts(Ui.AddPanel(this, LeftWidth + InterfacePage.Gap, 0, RightWidth, InterfacePage.PageHeight));
    }

    public void Refresh()
    {
        ChooseFreeMachine();
        foreach (Section section in _sections)
        {
            section.Refresh();
        }

        UpdateNumbers();
    }

    // ---------- machine ----------

    /// <summary>Keeps the chosen machine as long as it is free, otherwise takes the free one with the most VRAM.</summary>
    private void ChooseFreeMachine()
    {
        if (_plan.Machine is { } chosen && Game.State.Pcs.Contains(chosen) && Game.IsFree(chosen))
        {
            return;
        }

        ChooseMachine(Game.State.Pcs.Where(Game.IsFree).MaxBy(pc => Game.GetVram([pc])));
        if (_plan.SizeShare < 0 && _plan.Machine != null)
        {
            _plan.SizeShare = Game.State.Models.Count == 0 ? 0.5 : GetShareOf(GetVram());
        }
    }

    /// <summary>The size stays the same if the new machine is big enough for it.</summary>
    private void ChooseMachine(Pc? pc)
    {
        double size = GetChosenSize();
        _plan.Machine = pc;
        if (size > 0 && pc != null)
        {
            _plan.SizeShare = GetShareOf(size);
        }
    }

    private void BuildMachines(Section section)
    {
        const float gap = 8;
        float width = (Inside - (MostMachines - 1) * gap) / MostMachines;
        float x = Side;
        foreach (Pc pc in Game.State.Pcs)
        {
            bool isFree = Game.IsFree(pc);
            UiButton button = Ui.AddButton(section, "", x, 54, width, 62, () => ChooseMachine(pc), ButtonLook.FieldCard);
            if (!isFree)
            {
                button.Disabled = true;
                Ui.AddPanel(button, 0, 0, width, 62, UiStyle.Face, 14, UiStyle.Line);
                Ui.SetTip(button, MachineTexts.GetBusy(Game, pc));
            }

            Ui.AddText(button, Game.GetMachineName(pc), 0, 7, width, 18, isFree ? UiStyle.Text : UiStyle.SoftText, isFree ? 600 : 400, HorizontalAlignment.Center);
            string about = isFree ? MachineTexts.Memory(Game.GetVram([pc])) : MachineTexts.GetStatus(Game, pc);
            Ui.AddText(button, about == "Switched off" ? "Off" : about, 0, 32, width, 16, isFree ? UiStyle.Text : UiStyle.SoftText, 400, HorizontalAlignment.Center);
            section.Track(() => button.SetSelected(pc == _plan.Machine));
            x += width + gap;
        }
    }

    private double GetVram() => _plan.Machine is { } pc ? Game.GetVram([pc]) : 0;

    // ---------- size ----------

    private void BuildSize(Panel panel)
    {
        Ui.AddText(panel, "New model", Side, 17, 100, 19, null, 600);
        Ui.AddText(panel, "It learns from zero and has to fit into one machine.", 135, 18, 640, 17, UiStyle.SoftText);
        Ui.AddButton(panel, "Machines", LeftWidth - Side - 99, 14, 99, 32, () => _host.OpenPage(InterfacePageId.Machines), ButtonLook.Normal, 17);

        var machines = new Section(() => string.Join('|', Game.State.Pcs.Select(pc => $"{Game.IsFree(pc)} {MachineTexts.GetBusy(Game, pc)} {Game.GetVram([pc])}")), BuildMachines);
        panel.AddChild(machines);
        _sections.Add(machines);

        _digits = new DigitRow { Position = new Vector2(Side, 126), Size = new Vector2(Inside, 116) };
        panel.AddChild(_digits);
        _zones = new MemoryZones { Position = new Vector2(Side, 243), Size = new Vector2(Inside, 28) };
        panel.AddChild(_zones);
        _slider = new UiSlider { Position = new Vector2(Side, 273), Size = new Vector2(Inside, 38), KnobSize = KnobSize };
        _slider.Moved += share =>
        {
            _plan.SizeShare = share;
            UpdateNumbers();
        };
        panel.AddChild(_slider);

        var more = new Section(() => $"{GetLimitReason()} {_plan.Machine?.Form}", BuildLimit);
        panel.AddChild(more);
        _sections.Add(more);
    }

    /// <summary>What limits the size and how to get more of it. Shown in red only when the slider hits 100 %.</summary>
    private void BuildLimit(Section section)
    {
        float right = LeftWidth - Side;
        _limitButton = null;
        if (_plan.Machine is { } pc)
        {
            (string text, string category) = GetLimitReason() switch
            {
                "data" => ("Get more data", ShopPage.DataCategory),
                "storage" => (pc.IsServer ? "Get storage" : "Get a bigger SSD", PartKinds.Ssd),
                _ => ("Get a GPU", PartKinds.Gpu),
            };
            float width = Ui.Measure(text, 17) + 28;
            _limitButton = Ui.AddButton(section, text, right - width, 314, width, 32, () => _host.OpenShop(category, pc), ButtonLook.Normal, 17);
            right -= width + 12;
        }

        _limitText = Ui.AddText(section, "", Side, 318, right - Side, 17, UiStyle.Bad, 600, HorizontalAlignment.Left);
    }

    private double GetMemoryLimit() => _plan.Machine is { } pc ? Game.GetMemoryLimit(pc) : 0;

    private double GetLimit() => Math.Min(Math.Min(GetMemoryLimit(), Game.GetDataLimit(_plan.CreateMix())), Game.StorageFree);

    private string GetLimitReason()
    {
        double limit = GetLimit();
        return limit >= GetMemoryLimit() ? "memory" : limit >= Game.GetDataLimit(_plan.CreateMix()) ? "data" : "storage";
    }

    /// <summary>Only show the limiting reason (in red) when the slider is maxed out or training cannot start.</summary>
    private void ShowFit()
    {
        bool atLimit = _plan.Machine == null || GetLimit() < Rules.SmallestModel || _plan.SizeShare >= 0.999;
        _limitText.Visible = atLimit;
        if (_limitButton != null)
        {
            _limitButton.Visible = atLimit;
        }

        if (atLimit)
        {
            Ui.Show(_limitText, GetLimitText(), UiStyle.Bad);
        }
    }

    private string GetLimitText()
    {
        if (_plan.Machine == null)
        {
            return Game.State.IsFuseTripped ? "Cannot train: no power" : Game.RunningPcs.Count == 0 ? "Cannot train: all machines are off" : "Cannot train: all machines are busy";
        }

        string reason = GetLimitReason() switch
        {
            "data" => "training data",
            "storage" => "free storage",
            _ => "VRAM and RAM",
        };
        return GetLimit() < Rules.SmallestModel
            ? $"Cannot train: not enough {reason}"
            : $"Cannot train larger: limited by {reason} (max {MachineTexts.Parameters(GetLimit())})";
    }

    /// <summary>The slider works in equal steps of growth. Sizes are rounded to two digits, like 5,000 or 140,000.</summary>
    private double GetChosenSize()
    {
        double limit = GetLimit();
        if (limit < Rules.SmallestModel)
        {
            return 0;
        }

        if (_plan.SizeShare >= 0.999)
        {
            return limit;
        }

        double size = Rules.SmallestModel * Math.Pow(limit / Rules.SmallestModel, _plan.SizeShare);
        double step = Math.Pow(10, Math.Floor(Math.Log10(size)) - 1);
        return Math.Min(limit, Math.Round(size / step) * step);
    }

    private double GetShareOf(double size)
    {
        double limit = GetLimit();
        return limit <= Rules.SmallestModel ? 1 : Math.Clamp(Math.Log(Math.Max(size, Rules.SmallestModel) / Rules.SmallestModel) / Math.Log(limit / Rules.SmallestModel), 0, 1);
    }

    // ---------- texts ----------

    private void BuildMix(Panel panel)
    {
        TipLabel title = Ui.AddTipText(panel, "Training data", "The texts the model learns from. Their mix decides what kind of model it becomes: 40 % texts of one field make a specialist, 70 % bring its full bonus.", Side, 12, 19, UiStyle.Text, 600);
        Label count = Ui.AddText(panel, "", Side + title.Size.X + 12, 14, 160, 16, UiStyle.SoftText);
        _updates.Add(() => Ui.Show(count, $"{_plan.Mix.Count} of at most {TrainingPlan.MaxDatasets}"));
        AddResult(panel);

        var shares = new Section(() => string.Join(',', _plan.Mix.Select(entry => entry.Id)), BuildShares) { Position = new Vector2(Side, 47) };
        panel.AddChild(shares);
        _sections.Add(shares);

        Ui.AddPanel(panel, Side, 209, Inside, 1, UiStyle.Line, 0);
        var kinds = new Section(() => string.Join(',', Game.State.DatasetIds), BuildKinds) { Position = new Vector2(Side, 220) };
        panel.AddChild(kinds);
        _sections.Add(kinds);

        var chips = new Section(() => $"{_plan.ShownKind}|{string.Join(',', Game.State.DatasetIds)}|{string.Join(',', _plan.Mix.Select(entry => entry.Id))}", BuildChips);
        Ui.AddScroll(panel, Side, 262, Inside + 14, 122, chips);
        _sections.Add(chips);
    }

    /// <summary>"Becomes a Coding model", the kind in its colour.</summary>
    private void AddResult(Panel panel)
    {
        const int size = 17;
        const float y = 14;
        Label before = Ui.AddText(panel, "", 0, y, 200, size, UiStyle.SoftText);
        Label kind = Ui.AddText(panel, "", 0, y, 200, size, null, 600);
        Label after = Ui.AddText(panel, "", 0, y, 500, size, UiStyle.SoftText);
        _updates.Add(() =>
        {
            IReadOnlyDictionary<string, double> mix = _plan.CreateMix();
            string id = Game.GetKindOfMix(mix);
            string name = Game.Data.GetModelKind(id).Name;
            bool isWeak = Game.GetMixQuality(mix) < 0.999;
            Color color = isWeak ? UiStyle.Bad : UiStyle.SoftText;
            bool isGeneral = id == "general";
            string bonus = "";
            if (!isGeneral)
            {
                double current = Game.GetKindValue(id, mix) - 1;
                double max = Game.Data.GetModelKind(id).Value - 1;
                string currentText = Ui.Percent(current);
                string maxText = Ui.Percent(max);
                bonus = current >= max - 0.001 || currentText == maxText ? $" (+{maxText})" : $" (+{currentText} of {maxText})";
            }

            string result = isWeak ? $"model{bonus}, but it speaks badly without 20 % general texts" : $"model{bonus}";
            string become = "AEIOU".Contains(name[0]) ? "Becomes an" : "Becomes a";
            Ui.Show(after, isGeneral ? $"{become} {name} {result}" : result, color);
            Ui.Show(kind, isGeneral ? "" : name, UiStyle.GetKindColor(id));
            Ui.Show(before, isGeneral ? "" : become, color);
            float right = LeftWidth - Side;
            foreach ((Label label, int weight) in new[] { (after, 400), (kind, 600), (before, 400) })
            {
                label.Size = new Vector2(Ui.Measure(label.Text, size, weight) + 2, label.Size.Y);
                label.Position = new Vector2(right - label.Size.X, y);
                right -= label.Size.X + 3;
            }
        });
    }

    /// <summary>One slider for every dataset of the mix. More than four stand in two columns.</summary>
    private void BuildShares(Section section)
    {
        const float rowHeight = 40;
        bool isWide = _plan.Mix.Count > 4;
        float width = isWide ? (Inside - 36) / 2 : Inside;
        float nameWidth = isWide ? 226 : 284;
        int textSize = isWide ? 16 : 18;
        for (int number = 0; number < _plan.Mix.Count; number++)
        {
            string id = _plan.Mix[number].Id;
            int index = number;
            Dataset dataset = Game.Data.GetDataset(id);
            float x = isWide && number % 2 == 1 ? width + 36 : 0;
            float y = (isWide ? number / 2 : number) * rowHeight;
            float right = x + width;
            float percentRight = right - (isWide ? 40 : 242);
            float sliderX = x + 21 + nameWidth + 10;
            Ui.AddDot(section, x, y + 14, 11, UiStyle.GetKindColor(dataset.Kind));
            Label name = Ui.AddText(section, dataset.Name, x + 21, y + (isWide ? 8 : 7), nameWidth, textSize);
            name.MouseFilter = MouseFilterEnum.Pass;
            var slider = new UiSlider
            {
                Position = new Vector2(sliderX, y), Size = new Vector2(percentRight - (isWide ? 58 : 66) - sliderX, rowHeight), KnobSize = 26, TrackHeight = 10,
                FillColor = UiStyle.GetKindColor(dataset.Kind), IsLocked = _plan.Mix.Count == 1,
            };
            slider.Moved += share =>
            {
                _plan.SetShare(id, share * 100);
                _host.RefreshSoon();
            };
            section.AddChild(slider);
            Label percent = Ui.AddText(section, "", percentRight - 56, y + (isWide ? 8 : 7), 56, textSize, null, 600, HorizontalAlignment.Right);
            Label? enough = isWide ? null : Ui.AddText(section, "", right - 232, y + 8, 190, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            UiButton remove = Ui.AddButton(section, "\u00d7", right - 32, y + 4, 32, 32, () => _plan.Toggle(id), ButtonLook.Quiet, 22);
            remove.Visible = _plan.Mix.Count > 1;
            Ui.SetTip(remove, $"Learn without {dataset.Name}");
            section.Track(() =>
            {
                double share = _plan.Mix[index].Share;
                if (!slider.IsDragged)
                {
                    slider.Value = share / 100;
                }

                Ui.Show(percent, $"{_plan.GetPercents()[index]} %");
                double limit = dataset.Supports / (share / 100);
                string text = $"enough for {MachineTexts.Parameters(limit)}";
                Ui.SetTip(name, $"{dataset.Name}, {text}");
                if (enough != null)
                {
                    bool isLimit = limit <= Game.GetDataLimit(_plan.CreateMix()) * 1.001 && GetLimitReason() == "data";
                    Ui.Show(enough, text, isLimit ? UiStyle.Gold : UiStyle.SoftText);
                }
            });
        }
    }

    /// <summary>A tab for every kind of which the player owns datasets, with their number.</summary>
    private void BuildKinds(Section section)
    {
        var counts = Game.State.DatasetIds.CountBy(id => Game.Data.GetDataset(id).Kind).ToDictionary();
        List<ModelKind> kinds = [.. Game.Data.Balance.Kinds.Where(kind => counts.ContainsKey(kind.Id))];
        if (kinds.Count < 2)
        {
            Ui.AddText(section, "Your datasets", 0, 5, 200, 16, UiStyle.SoftText);
            return;
        }

        // Eight kinds with many datasets each only fit with smaller letters.
        int size = 16;
        while (size > 12 && kinds.Sum(kind => GetTabWidth(kind, size)) + 2 * (kinds.Count - 1) > Inside)
        {
            size--;
        }

        float x = 0;
        foreach (ModelKind kind in kinds)
        {
            float width = GetTabWidth(kind, size);
            float nameWidth = Ui.Measure(kind.Name, size) + 2;
            UiButton tab = Ui.AddButton(section, "", x, 0, width, 32, () => _plan.ShownKind = kind.Id, ButtonLook.Quiet);
            Ui.AddDot(tab, 8, 10, 11, UiStyle.GetKindColor(kind.Id));
            float top = (32 - Ui.GetLineHeight(size)) / 2;
            Label name = Ui.AddText(tab, kind.Name, 26, top, nameWidth, size, UiStyle.SoftText);
            Label number = Ui.AddText(tab, counts[kind.Id].ToString(), 26 + nameWidth + 5, top, width - 31 - nameWidth, size, UiStyle.SoftText, 600);
            section.Track(() =>
            {
                bool isShown = _plan.ShownKind == kind.Id;
                tab.SetSelected(isShown);
                Ui.Show(name, name.Text, isShown ? UiStyle.Text : UiStyle.SoftText);
                Ui.Show(number, number.Text, isShown ? UiStyle.Text : UiStyle.SoftText);
            });
            x += width + 2;
        }

        float GetTabWidth(ModelKind kind, int textSize) => 26 + Ui.Measure(kind.Name, textSize) + 2 + 5 + Ui.Measure(counts[kind.Id].ToString(), textSize, 600) + 10;
    }

    /// <summary>The datasets of the shown kind, a click adds or removes them.</summary>
    private void BuildChips(Section section)
    {
        const float height = 36;
        bool isFull = _plan.Mix.Count >= TrainingPlan.MaxDatasets;
        var chips = new List<Control>();
        foreach (Dataset dataset in Game.State.DatasetIds.Select(Game.Data.GetDataset).Where(dataset => dataset.Kind == _plan.ShownKind).OrderByDescending(dataset => dataset.Supports))
        {
            bool isUsed = _plan.Contains(dataset.Id);
            bool isLocked = !isUsed && isFull;
            string supports = MachineTexts.Parameters(dataset.Supports);
            float nameWidth = Ui.Measure(dataset.Name, 17) + 3;
            float supportsWidth = Ui.Measure(supports, 16) + 3;
            UiButton chip = Ui.AddButton(section, "", 0, 0, 13 + nameWidth + 6 + supportsWidth + 10, height, () => _plan.Toggle(dataset.Id), ButtonLook.FieldCard);
            chip.SetSelected(isUsed);
            chip.Disabled = isLocked;
            Ui.AddText(chip, dataset.Name, 13, 6, nameWidth, 17, isLocked ? UiStyle.SoftText : UiStyle.Text);
            Ui.AddText(chip, supports, 13 + nameWidth + 6, 7, supportsWidth, 16, UiStyle.SoftText);
            Ui.SetTip(chip, isUsed ? _plan.Mix.Count > 1 ? "Click to remove it" : "The only dataset of the mix" : isFull ? "Remove one to add another" : $"Alone enough for {supports} parameters");
            chips.Add(chip);
        }

        float used = Ui.Flow(chips, 0, 0, Inside, 8, 6);
        if (Game.State.DatasetIds.Count == 1)
        {
            Ui.AddText(section, "More texts from the shop make bigger models and specialists possible.", 0, used + 10, Inside, 17, UiStyle.SoftText);
            used += 40;
        }

        section.CustomMinimumSize = new Vector2(Inside, used);
    }

    // ---------- facts, tokenizer, start ----------

    private void BuildFacts(Panel panel)
    {
        AddFact(panel, 0, "Memory", "One parameter needs 1 KB, so 1M parameters need 1 GB. What fits in the VRAM runs at full speed, the part in the RAM is 5 times slower.", GetMemoryText);
        AddFact(panel, 1, "Speed", "", () =>
        {
            if (_plan.Machine is not { } pc || GetChosenSize() is not (> 0 and var size))
            {
                return "nothing";
            }

            double slower = Game.GetSlowness(size, pc);
            return slower > 1.005 ? $"{Ui.Number(slower)} times slower" : "full speed";
        });
        AddFact(panel, 2, "Answers with", "Tokens per second. A good tokenizer puts more letters into every token.", () =>
            $"{(GetSpeed() > 0 ? Ui.Rate(GetSpeed()) : "0")} tok/s");
        AddFact(panel, 3, "You wait about", "How long you wait for the answers before you can rate them. Bigger models are better, but slower.", () =>
        {
            double letters = GetSpeed() * GetLettersPerToken(GetTokenizer());
            return letters <= 0 ? "no answers" : $"{Ui.Number(GetAnswerLetters() / letters, GetAnswerLetters() / letters < 10 ? "0.0" : "0")} s per answer";
        });
        AddFact(panel, 4, "Can reach", "How well a model of this size can speak at best.", () =>
            GetChosenSize() > 0 ? Speech.Stages[(int)Speech.GetStage(GetChosenSize()) - 1].Name : "nothing");
        AddFact(panel, 5, "Storage", "A finished model needs as much storage as memory: 1 KB for each parameter.", () =>
            $"{(GetChosenSize() > 0 ? $"{MachineTexts.Memory(GetChosenSize())} of " : "")}{MachineTexts.Memory(Math.Max(0, Game.StorageFree))} free");

        Ui.AddTipText(panel, "Tokenizer", "The model gets its own copy. A tokenizer helps most with the texts it was made for.", FactsSide, 217, 19, UiStyle.Text, 600);
        Ui.AddText(panel, "speed with this mix", RightWidth - FactsSide - 200, 218, 200, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        var list = new Section(() => string.Join('|', Game.State.Tokenizers.Select(tokenizer => $"{tokenizer.Id} {tokenizer.Tokens.Count == 0} {string.Join(',', tokenizer.DatasetIds)}")), BuildTokenizers);
        Ui.AddScroll(panel, FactsSide, 254, FactsInside + 14, 362, list);
        _sections.Add(list);

        Label problem = Ui.AddParagraph(panel, "", FactsSide, 622, FactsInside, 17, UiStyle.Bad);
        problem.Size = new Vector2(FactsInside, 64);
        problem.VerticalAlignment = VerticalAlignment.Bottom;
        UiButton start = Ui.AddButton(panel, "", FactsSide, 696, FactsInside, 56, Start, ButtonLook.Main, 21);
        _updates.Add(() =>
        {
            string? text = GetProblem();
            Ui.Show(problem, text ?? GetHint(), text == null ? UiStyle.SoftText : UiStyle.Bad);
            Ui.Show(start, _plan.Machine is { } pc ? $"Start training on {Game.GetMachineName(pc)}" : "Open Machines");
            start.Disabled = text != null && _plan.Machine != null;
        });
    }

    private void Start()
    {
        if (_plan.Machine is not { } pc)
        {
            _host.OpenPage(InterfacePageId.Machines);
        }
        else if (!Game.StartTraining(GetChosenSize(), _plan.CreateMix(), GetTokenizer(), pc))
        {
            _host.PlaySound("denied");
        }
    }

    private void AddFact(Panel panel, int row, string name, string tip, Func<string> getText)
    {
        float y = 19 + row * 31;
        if (tip.Length > 0)
        {
            Ui.AddTipText(panel, name, tip, FactsSide, y, 19);
        }
        else
        {
            Ui.AddText(panel, name, FactsSide, y, 150, 19, UiStyle.SoftText);
        }

        Label value = Ui.AddText(panel, "", 150, y, RightWidth - 150 - FactsSide, 19, null, 600, HorizontalAlignment.Right);
        _updates.Add(() => Ui.Show(value, getText()));
    }

    private void BuildTokenizers(Section section)
    {
        const float height = 66;
        float y = 0;
        foreach (Tokenizer tokenizer in Game.State.Tokenizers)
        {
            UiButton card = Ui.AddButton(section, "", 0, y, FactsInside, height, () => _plan.TokenizerId = tokenizer.Id, ButtonLook.FieldCard);
            Ui.AddText(card, tokenizer.Name, 16, 7, 250, 18, null, 600);
            Ui.AddText(card, tokenizer.Tokens.Count == 0 ? "No tokens yet" : MachineLook.GetTexts(Game, tokenizer), 16, 35, 270, 16, UiStyle.SoftText);
            Label speed = Ui.AddText(card, "", FactsInside - 16 - 80, 19, 80, 20, null, 600, HorizontalAlignment.Right);
            section.Track(() =>
            {
                card.SetSelected(GetTokenizer() == tokenizer);
                double letters = GetLettersPerToken(tokenizer);
                Ui.Show(speed, $"{Ui.Number(letters, "0.00")}x", letters > 1.005 ? UiStyle.Good : UiStyle.SoftText);
            });
            y += height + 8;
        }

        section.CustomMinimumSize = new Vector2(FactsInside, y - 8);
    }

    private Tokenizer GetTokenizer() => Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _plan.TokenizerId)
        ?? Game.State.Tokenizers.MaxBy(GetLettersPerToken)!;

    private double GetLettersPerToken(Tokenizer tokenizer) => Game.TokenizerRules.MeasureMix(tokenizer.Tokens, _plan.CreateMix());

    private double GetSpeed() => GetChosenSize() > 0 && _plan.Machine is { } pc ? Game.GetTokensPerSecond(GetChosenSize(), pc) : 0;

    /// <summary>Usual length of an answer: small models say less.</summary>
    private double GetAnswerLetters() => Speech.GetStage(Math.Max(Rules.SmallestModel, GetChosenSize())) < 3 ? 160 : 380;

    private string GetMemoryText()
    {
        double size = GetChosenSize();
        if (size <= 0)
        {
            return "nothing";
        }

        double ram = Math.Max(0, 1 - GetVram() / size);
        return ram < 0.005 ? $"{MachineTexts.Memory(size)} VRAM" : $"{MachineTexts.Memory(size * (1 - ram))} + {MachineTexts.Memory(size * ram)} RAM";
    }

    private string? GetProblem()
    {
        if (Game.State.IsFuseTripped)
        {
            return "No power. Flip the switch at the fuse box beside the garage door.";
        }

        if (_plan.Machine is not { } pc)
        {
            return "All machines are busy or switched off. Stop a job on the Machines page.";
        }

        return Game.StorageFree < Rules.SmallestModel ? "The storage is full. Delete a model or get a bigger SSD."
            : Game.GetStartProblem(Math.Max(Rules.SmallestModel, GetChosenSize()), _plan.CreateMix(), pc);
    }

    private string GetHint()
    {
        if (GetTokenizer().Tokens.Count == 0)
        {
            return "Find some tokens in the Tokenizer first, then the model answers faster.";
        }

        IReadOnlyDictionary<string, double> mix = _plan.CreateMix();
        Dataset? better = Game.State.DatasetIds.Select(Game.Data.GetDataset)
            .Where(dataset => dataset.Kind == "general" && !_plan.Contains(dataset.Id) && dataset.Supports > Game.GetDataLimit(mix)).MaxBy(dataset => dataset.Supports);
        return better != null && GetLimitReason() == "data" ? $"{better.Name} would allow a bigger model." : "";
    }

    private void UpdateNumbers()
    {
        double limit = GetLimit();
        double vram = GetVram();
        _digits.ShowNumber(GetChosenSize());
        _slider.IsLocked = limit < Rules.SmallestModel;
        if (!_slider.IsDragged)
        {
            _slider.Value = _slider.IsLocked ? 0 : _plan.SizeShare;
        }

        if (_plan.Machine is { } pc)
        {
            _zones.ShowBorder(limit <= vram * 1.001 ? 1 : GetShareOf(vram), KnobSize, MachineTexts.Memory(vram), MachineTexts.Memory(Game.GetRam([pc])));
        }
        else
        {
            _zones.ShowNote("no free machine");
        }

        ShowFit();
        foreach (Action update in _updates)
        {
            update();
        }
    }
}
