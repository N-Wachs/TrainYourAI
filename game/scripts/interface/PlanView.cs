using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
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
    private readonly TrainingPage _page;
    private readonly TrainingPlan _plan;
    private readonly List<Section> _sections = [];
    private readonly List<Action> _updates = [];

    private DigitRow _digits = null!;
    private UiSlider _slider = null!;
    private MemoryZones _zones = null!;
    private UiButton? _limitButton;

    // What follows from the plan, see Measure.
    private readonly Dictionary<Tokenizer, double> _lettersPerToken = [];
    private IReadOnlyDictionary<string, double> _mix = new Dictionary<string, double>();
    private double _size;
    private double _limit;
    private double _dataLimit;
    private string _limitReason = "";
    private Tokenizer _tokenizer = null!;

    public PlanView(PcInterface host, TrainingPage page)
    {
        _host = host;
        _page = page;
        _plan = host.Plan;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private Rules Game => _host.Game;

    public override void _Ready()
    {
        BuildSize(Ui.AddPanel(this, 0, 0, LeftWidth, SizeHeight));
        BuildMix(Ui.AddPanel(this, 0, SizeHeight + InterfacePage.Gap, LeftWidth, InterfacePage.PageHeight - SizeHeight - InterfacePage.Gap));
        BuildFacts(Ui.AddPanel(this, LeftWidth + InterfacePage.Gap, 0, RightWidth, InterfacePage.PageHeight));
    }

    public void Refresh()
    {
        _plan.Update();
        Measure();
        foreach (Section section in _sections)
        {
            section.Refresh();
        }

        ShowNumbers();
    }

    /// <summary>
    /// Nearly every text needs the same values, so they are determined once before all of them. Above all the tokenizers:
    /// as long as nobody has chosen one, all have to be measured to find the best.
    /// </summary>
    private void Measure()
    {
        _mix = _plan.CreateMix();
        _size = _plan.GetSize();
        _limit = _plan.GetLimit();
        _dataLimit = Game.GetDataLimit(_mix);
        _limitReason = _limit >= _plan.GetMemoryLimit() ? "memory" : _limit >= _dataLimit ? "data" : "storage";
        _lettersPerToken.Clear();
        _tokenizer = Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _plan.TokenizerId) ?? Game.State.Tokenizers.MaxBy(GetLettersPerToken)!;
    }

    // ---------- changes ----------

    private bool Edit(PlanEdit edit)
    {
        bool isDone = _host.EditPlan(edit);
        if (!isDone)
        {
            _host.PlaySound("denied");
        }

        return isDone;
    }

    private void Connect(UiSlider slider, string name)
    {
        slider.Grabbed += () =>
        {
            if (!Edit(new GrabSlider(name)))
            {
                slider.LetGo();
            }
        };
        slider.Moved += share =>
        {
            _host.EditPlan(new MoveSlider(name, share));
            _host.RefreshSoon();
        };
        slider.Released += () => _host.EditPlan(new ReleaseSlider(name));
    }

    /// <summary>The slider of somebody else cannot be moved and has an edge in the colour of this player.</summary>
    private void ShowHolder(UiSlider slider, string name)
    {
        slider.IsBlocked = _plan.IsBlocked(name, _host.PlayerNumber);
        slider.HolderColor = slider.IsBlocked && _plan.GetHolder(name) is { } holder ? _host.GetPlayerColor(holder) : null;
    }

    // ---------- machine ----------

    private void BuildMachines(Section section)
    {
        const float gap = 8;
        float width = (Inside - (MostMachines - 1) * gap) / MostMachines;
        float x = Side;
        foreach (Pc pc in Game.State.Pcs)
        {
            bool isFree = Game.IsFree(pc);
            UiButton button = Ui.AddButton(section, "", x, 54, width, 62, () => Edit(new UseMachine(Game.State.Pcs.IndexOf(pc))), ButtonLook.FieldCard);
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
        Connect(_slider, TrainingPlan.SizeSlider);
        _slider.Moved += _ =>
        {
            Measure();
            ShowNumbers();
        };
        panel.AddChild(_slider);

        var more = new Section(() => $"{_limitReason} {_plan.Machine?.Form}", BuildLimit);
        panel.AddChild(more);
        _sections.Add(more);
    }

    /// <summary>Shortcut to the shop for whatever currently limits the size. Shown when the slider hits 100 %.</summary>
    private void BuildLimit(Section section)
    {
        float right = LeftWidth - Side;
        _limitButton = null;
        if (_plan.Machine is { } pc)
        {
            (string text, string category) = _limitReason switch
            {
                "data" => ("Get more data", ShopPage.DataCategory),
                "storage" => (pc.IsServer ? "Get storage" : "Get a bigger SSD", PartKinds.Ssd),
                _ => ("Get a GPU", PartKinds.Gpu),
            };
            float width = Ui.Measure(text, 17) + 28;
            _limitButton = Ui.AddButton(section, text, right - width, 314, width, 32, () => _host.OpenShop(category, pc), ButtonLook.Normal, 17);
        }
    }

    private bool IsAtLimit() => _plan.Machine != null && (_plan.SizeShare >= 0.999 || _limit < Rules.SmallestModel);

    /// <summary>Only show the shop shortcut under the slider when the slider hits 100 %.</summary>
    private void ShowFit()
    {
        if (_limitButton != null)
        {
            _limitButton.Visible = IsAtLimit();
        }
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

        var chips = new Section(() => $"{_page.ShownKind}|{string.Join(',', Game.State.DatasetIds)}|{string.Join(',', _plan.Mix.Select(entry => entry.Id))}", BuildChips);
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
            string id = Game.GetKindOfMix(_mix);
            string name = Game.Data.GetModelKind(id).Name;
            bool isWeak = Game.GetMixQuality(_mix) < 0.999;
            Color color = isWeak ? UiStyle.Bad : UiStyle.SoftText;
            bool isGeneral = id == GameData.GeneralKind;
            string bonus = "";
            if (!isGeneral)
            {
                double current = Game.GetKindValue(id, _mix) - 1;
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
            Connect(slider, id);
            section.AddChild(slider);
            Label percent = Ui.AddText(section, "", percentRight - 56, y + (isWide ? 8 : 7), 56, textSize, null, 600, HorizontalAlignment.Right);
            Label? enough = isWide ? null : Ui.AddText(section, "", right - 232, y + 8, 190, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            UiButton remove = Ui.AddButton(section, "\u00d7", right - 32, y + 4, 32, 32, () => Edit(new UseDataset(id, false)), ButtonLook.Quiet, 22);
            remove.Visible = _plan.Mix.Count > 1;
            Ui.SetTip(remove, $"Learn without {dataset.Name}");
            section.Track(() =>
            {
                ShowHolder(slider, id);
                remove.Disabled = _plan.IsBlocked(id, _host.PlayerNumber);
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
                    bool isLimit = limit <= _dataLimit * 1.001 && _limitReason == "data";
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
            UiButton tab = Ui.AddButton(section, "", x, 0, width, 32, () => _page.ShownKind = kind.Id, ButtonLook.Quiet, place: $"~kind:{kind.Id}");
            Ui.AddDot(tab, 8, 10, 11, UiStyle.GetKindColor(kind.Id));
            float top = (32 - Ui.GetLineHeight(size)) / 2;
            Label name = Ui.AddText(tab, kind.Name, 26, top, nameWidth, size, UiStyle.SoftText);
            Label number = Ui.AddText(tab, counts[kind.Id].ToString(), 26 + nameWidth + 5, top, width - 31 - nameWidth, size, UiStyle.SoftText, 600);
            section.Track(() =>
            {
                bool isShown = _page.ShownKind == kind.Id;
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
        foreach (Dataset dataset in Game.State.DatasetIds.Select(Game.Data.GetDataset).Where(dataset => dataset.Kind == _page.ShownKind).OrderByDescending(dataset => dataset.Supports))
        {
            bool isUsed = _plan.Contains(dataset.Id);
            bool isLocked = !isUsed && isFull;
            string supports = MachineTexts.Parameters(dataset.Supports);
            float nameWidth = Ui.Measure(dataset.Name, 17) + 3;
            float supportsWidth = Ui.Measure(supports, 16) + 3;
            UiButton chip = Ui.AddButton(section, "", 0, 0, 13 + nameWidth + 6 + supportsWidth + 10, height, () => Edit(new UseDataset(dataset.Id, !_plan.Contains(dataset.Id))), ButtonLook.FieldCard);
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
        AddFact(panel, 0, "Memory", "One parameter needs 1 KB, so 1M parameters need 1 GB. What fits in the VRAM runs at full speed, the part in the RAM is 5 times slower.",
            GetMemoryText, () => IsAtLimit() && _limitReason == "memory" ? UiStyle.Bad : UiStyle.Text);
        AddFact(panel, 1, "Speed", "", () =>
        {
            if (_plan.Machine is not { } pc || _size <= 0)
            {
                return "nothing";
            }

            double slower = Game.GetSlowness(_size, pc);
            return slower > 1.005 ? $"{Ui.Number(slower)} times slower" : "full speed";
        });
        AddFact(panel, 2, "Answers with", "Tokens per second. A good tokenizer puts more letters into every token.", () =>
            $"{(GetSpeed() > 0 ? Ui.Rate(GetSpeed()) : "0")} tok/s");
        AddFact(panel, 3, "You wait about", "How long you wait for the answers before you can rate them. Bigger models are better, but slower.", () =>
        {
            double letters = GetSpeed() * GetLettersPerToken(_tokenizer);
            return letters <= 0 ? "no answers" : $"{Ui.Number(GetAnswerLetters() / letters, GetAnswerLetters() / letters < 10 ? "0.0" : "0")} s per answer";
        });
        AddFact(panel, 4, "Can reach", "How well a model of this size can speak at best.", () =>
            _size > 0 ? Speech.Stages[(int)Speech.GetStage(_size) - 1].Name : "nothing");
        AddFact(panel, 5, "Data", "Biggest model that your chosen dataset mix supports.",
            () => $"max {MachineTexts.Parameters(_dataLimit)}",
            () => IsAtLimit() && _limitReason == "data" ? UiStyle.Bad : UiStyle.Text);
        AddFact(panel, 6, "Storage", "A finished model needs as much storage as memory: 1 KB for each parameter.", () =>
            $"{(_size > 0 ? $"{MachineTexts.Memory(_size)} of " : "")}{MachineTexts.Memory(Math.Max(0, Game.StorageFree))} free",
            () => IsAtLimit() && _limitReason == "storage" ? UiStyle.Bad : UiStyle.Text);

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
            return;
        }

        // The plan could have changed since the last refresh.
        Measure();
        if (!Game.StartTraining(_size, _mix, _tokenizer, pc))
        {
            _host.PlaySound("denied");
        }
    }

    private void AddFact(Panel panel, int row, string name, string tip, Func<string> getText, Func<Color>? getColor = null)
    {
        float y = 16 + row * 28;
        if (tip.Length > 0)
        {
            Ui.AddTipText(panel, name, tip, FactsSide, y, 18);
        }
        else
        {
            Ui.AddText(panel, name, FactsSide, y, 150, 18, UiStyle.SoftText);
        }

        Label value = Ui.AddText(panel, "", 150, y, RightWidth - 150 - FactsSide, 18, null, 600, HorizontalAlignment.Right);
        _updates.Add(() => Ui.Show(value, getText(), getColor?.Invoke()));
    }

    private void BuildTokenizers(Section section)
    {
        const float height = 66;
        float y = 0;
        foreach (Tokenizer tokenizer in Game.State.Tokenizers)
        {
            UiButton card = Ui.AddButton(section, "", 0, y, FactsInside, height, () => Edit(new UseTokenizer(tokenizer.Id)), ButtonLook.FieldCard);
            Ui.AddText(card, tokenizer.Name, 16, 7, 250, 18, null, 600);
            Ui.AddText(card, tokenizer.Tokens.Count == 0 ? "No tokens yet" : MachineLook.GetTexts(Game, tokenizer), 16, 35, 270, 16, UiStyle.SoftText);
            Label speed = Ui.AddText(card, "", FactsInside - 16 - 80, 19, 80, 20, null, 600, HorizontalAlignment.Right);
            section.Track(() =>
            {
                card.SetSelected(_tokenizer == tokenizer);
                double letters = GetLettersPerToken(tokenizer);
                Ui.Show(speed, $"{Ui.Number(letters, "0.00")}x", letters > 1.005 ? UiStyle.Good : UiStyle.SoftText);
            });
            y += height + 8;
        }

        section.CustomMinimumSize = new Vector2(FactsInside, y - 8);
    }

    private double GetLettersPerToken(Tokenizer tokenizer)
    {
        if (!_lettersPerToken.TryGetValue(tokenizer, out double letters))
        {
            _lettersPerToken[tokenizer] = letters = Game.TokenizerRules.MeasureMix(tokenizer.Tokens, _mix);
        }

        return letters;
    }

    private double GetSpeed() => _size > 0 && _plan.Machine is { } pc ? Game.GetTokensPerSecond(_size, pc) : 0;

    /// <summary>Usual length of an answer: small models say less.</summary>
    private double GetAnswerLetters() => Speech.GetStage(Math.Max(Rules.SmallestModel, _size)) < 3 ? 160 : 380;

    private string GetMemoryText()
    {
        if (_size <= 0)
        {
            return "nothing";
        }

        double ram = Math.Max(0, 1 - GetVram() / _size);
        return ram < 0.005 ? $"{MachineTexts.Memory(_size)} VRAM" : $"{MachineTexts.Memory(_size * (1 - ram))} + {MachineTexts.Memory(_size * ram)} RAM";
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
            : Game.GetStartProblem(Math.Max(Rules.SmallestModel, _size), _mix, pc);
    }

    private string GetHint()
    {
        if (_tokenizer.Tokens.Count == 0)
        {
            return "Find some tokens in the Tokenizer first, then the model answers faster.";
        }

        Dataset? better = Game.State.DatasetIds.Select(Game.Data.GetDataset)
            .Where(dataset => dataset.Kind == GameData.GeneralKind && !_plan.Contains(dataset.Id) && dataset.Supports > _dataLimit).MaxBy(dataset => dataset.Supports);
        return better != null && _limitReason == "data" ? $"{better.Name} would allow a bigger model." : "";
    }

    private void ShowNumbers()
    {
        double vram = GetVram();
        _digits.ShowNumber(_size);
        ShowHolder(_slider, TrainingPlan.SizeSlider);
        _slider.IsLocked = _limit < Rules.SmallestModel;
        if (!_slider.IsDragged)
        {
            _slider.Value = _slider.IsLocked ? 0 : _plan.SizeShare;
        }

        if (_plan.Machine is { } pc)
        {
            _zones.ShowBorder(_limit <= vram * 1.001 ? 1 : _plan.GetShareOf(vram), KnobSize, MachineTexts.Memory(vram), MachineTexts.Memory(Game.GetRam([pc])));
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
