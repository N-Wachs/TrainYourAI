using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Plans a new training: size, texts and tokenizer.</summary>
public partial class PlanView : Control
{
    private const float LeftWidth = 1020;
    private const float RightWidth = 414;
    private const float SizeHeight = 322;
    private const float Inside = LeftWidth - 48;
    private const int KnobSize = 34;

    private readonly PcInterface _host;
    private readonly TrainingPlan _plan;
    private readonly List<Section> _sections = [];
    private readonly List<Action> _updates = [];

    private DigitRow _digits = null!;
    private UiSlider _slider = null!;
    private MemoryZones _zones = null!;
    private Label _limitText = null!;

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
        }

        if (_plan.SizeShare < 0)
        {
            _plan.SizeShare = Game.State.Models.Count == 0 ? 0.5 : GetShareOf(Game.GetVram(Game.RunningPcs));
        }

        BuildSize(Ui.AddPanel(this, 0, 0, LeftWidth, SizeHeight));
        BuildMix(Ui.AddPanel(this, 0, SizeHeight + InterfacePage.Gap, LeftWidth, InterfacePage.PageHeight - SizeHeight - InterfacePage.Gap));
        BuildFacts(Ui.AddPanel(this, LeftWidth + InterfacePage.Gap, 0, RightWidth, InterfacePage.PageHeight));
    }

    public void Refresh()
    {
        foreach (Section section in _sections)
        {
            section.Refresh();
        }

        UpdateNumbers();
    }

    // ---------- size ----------

    private void BuildSize(Panel panel)
    {
        Ui.AddText(panel, "New model", 24, 16, 300, 22, null, 600);
        Ui.AddText(panel, "How many parameters should it have? It learns from zero.", 150, 17, 640, 19, UiStyle.SoftText);
        _digits = new DigitRow { Position = new Vector2(24, 60), Size = new Vector2(Inside, 124) };
        panel.AddChild(_digits);
        _zones = new MemoryZones { Position = new Vector2(24, 202), Size = new Vector2(Inside, 28) };
        panel.AddChild(_zones);
        _slider = new UiSlider { Position = new Vector2(24, 236), Size = new Vector2(Inside, 40), KnobSize = KnobSize };
        _slider.Moved += share =>
        {
            _plan.SizeShare = share;
            UpdateNumbers();
        };
        panel.AddChild(_slider);
        Ui.AddText(panel, "1,000", 24, 284, 100, 17, UiStyle.SoftText);

        var more = new Section(() => GetLimitReason(), section =>
        {
            (string text, Action action) = GetLimitReason() switch
            {
                "data" => ("Get more data", () => _host.OpenShop(ShopPage.DataCategory)),
                "storage" => ("Free some storage", () => _host.OpenPage(InterfacePageId.Models)),
                _ => ("Get a GPU", (Action)(() => _host.OpenShop("gpu"))),
            };
            float width = Ui.GetButtonWidth(text, 16);
            Ui.AddButton(section, text, LeftWidth - 24 - width, 281, width, 30, action, ButtonLook.Normal, 16);
            _limitText = Ui.AddText(section, "", LeftWidth - 24 - width - 14 - 560, 284, 560, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        });
        panel.AddChild(more);
        _sections.Add(more);
    }

    private double GetLimit() => Math.Min(Math.Min(Game.GetMemoryLimit(), Game.GetDataLimit(_plan.CreateMix())), Game.StorageFree);

    private string GetLimitReason()
    {
        double limit = GetLimit();
        return limit >= Game.GetMemoryLimit() ? "memory" : limit >= Game.GetDataLimit(_plan.CreateMix()) ? "data" : "storage";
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
        Ui.AddTipText(panel, "Training data", "The texts the model learns from. Their mix decides what kind of model it becomes: 40 % texts of one field make a specialist.", 24, 14, 22, UiStyle.Text, 600);
        Label becomes = Ui.AddText(panel, "", LeftWidth - 24 - 700, 16, 700, 19, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        _updates.Add(() =>
        {
            IReadOnlyDictionary<string, double> mix = _plan.CreateMix();
            string kind = Game.GetKindOfMix(mix);
            string name = Game.Data.GetModelKind(kind).Name;
            string text = Game.GetMixQuality(mix) < 0.999
                ? $"Becomes a {name} model, but it speaks badly without 20 % general texts"
                : kind == "general" ? "Becomes a General model" : $"Becomes a {name} model, worth {Ui.Percent(Game.GetKindValue(kind, mix) - 1)} more";
            Ui.Show(becomes, text, Game.GetMixQuality(mix) < 0.999 ? UiStyle.Bad : kind == "general" ? UiStyle.SoftText : UiStyle.GetKindColor(kind));
        });

        float height = panel.Size.Y - 60;
        Section content = new(() => string.Join(',', Game.State.DatasetIds) + "|" + string.Join(',', _plan.Mix.Select(entry => entry.Id)), section =>
        {
            float used = BuildShares(section);
            used = BuildChips(section, used);
            section.CustomMinimumSize = new Vector2(Inside, used);
        });
        Ui.AddScroll(panel, 24, 54, Inside + 14, height, content);
        _sections.Add(content);
    }

    /// <summary>The other datasets the player owns, a click adds them.</summary>
    private float BuildChips(Section section, float top)
    {
        if (Game.State.DatasetIds.Count == 1)
        {
            Ui.AddText(section, "More texts from the shop make bigger models and specialists possible.", 0, top + 12, Inside, 17, UiStyle.SoftText);
            return top + 44;
        }

        if (_plan.Mix.Count == Game.State.DatasetIds.Count)
        {
            return top;
        }

        bool isFull = _plan.Mix.Count >= TrainingPlan.MaxDatasets;
        Ui.AddText(section, isFull ? "Remove one to add another" : "Click to add", 0, top + 8, 400, 16, UiStyle.SoftText);
        var chips = new List<Control>();
        foreach (Dataset dataset in Game.State.DatasetIds.Select(Game.Data.GetDataset).OrderBy(dataset => GetKindOrder(dataset.Kind)).ThenBy(dataset => dataset.Supports))
        {
            if (_plan.Contains(dataset.Id))
            {
                continue;
            }

            var chip = new DatasetChip(Game.Data, dataset, () => _plan.Toggle(dataset.Id), false) { Disabled = isFull };
            Ui.SetTip(chip, $"{DatasetChip.GetKindName(Game.Data, dataset)}, alone enough for {NumberTexts.Parameters(dataset.Supports)} parameters.");
            section.AddChild(chip);
            chips.Add(chip);
        }

        return top + 40 + Ui.Flow(chips, 0, top + 40, Inside, 8, 8);
    }

    private float BuildShares(Section section)
    {
        const float rowHeight = 44;
        bool isWide = _plan.Mix.Count > 4;
        float width = isWide ? (Inside - 36) / 2 : Inside;
        for (int number = 0; number < _plan.Mix.Count; number++)
        {
            string id = _plan.Mix[number].Id;
            int index = number;
            Dataset dataset = Game.Data.GetDataset(id);
            float x = isWide && number % 2 == 1 ? width + 36 : 0;
            float y = (isWide ? number / 2 : number) * rowHeight;
            float nameWidth = isWide ? 206 : 250;
            float right = x + width - 40;
            Ui.AddDot(section, x, y + 14, 11, UiStyle.GetKindColor(dataset.Kind));
            Ui.AddText(section, dataset.Name, x + 20, y + 6, nameWidth, 18);
            float sliderWidth = width - 40 - 28 - nameWidth - (isWide ? 60 : 280);
            var slider = new UiSlider
            {
                Position = new Vector2(x + nameWidth + 28, y), Size = new Vector2(sliderWidth, 40), KnobSize = 26, TrackHeight = 10,
                FillColor = UiStyle.GetKindColor(dataset.Kind), IsLocked = _plan.Mix.Count == 1,
            };
            slider.Moved += share =>
            {
                _plan.SetShare(id, share * 100);
                _host.RefreshSoon();
            };
            section.AddChild(slider);
            Label percent = Ui.AddText(section, "", x + nameWidth + 28 + sliderWidth + 4, y + 6, 56, 19, null, 600, HorizontalAlignment.Right);
            Label? enough = isWide ? null : Ui.AddText(section, "", right - 210, y + 7, 200, 17, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            UiButton remove = Ui.AddButton(section, "\u00d7", right + 4, y + 4, 32, 32, () => _plan.Toggle(id), ButtonLook.Quiet, 22);
            remove.Visible = _plan.Mix.Count > 1;
            Ui.SetTip(remove, $"Learn without {dataset.Name}.");
            section.Track(() =>
            {
                if (index >= _plan.Mix.Count)
                {
                    return;
                }

                double share = _plan.Mix[index].Share;
                if (!slider.IsDragged)
                {
                    slider.Value = share / 100;
                }

                Ui.Show(percent, $"{_plan.GetPercents()[index]} %");
                if (enough != null)
                {
                    double limit = dataset.Supports / (share / 100);
                    bool isLimit = limit <= Game.GetDataLimit(_plan.CreateMix()) * 1.001 && GetLimitReason() == "data";
                    Ui.Show(enough, $"enough for {NumberTexts.Parameters(limit)}", isLimit ? UiStyle.Gold : UiStyle.SoftText);
                }
            });
        }

        int rows = isWide ? (_plan.Mix.Count + 1) / 2 : _plan.Mix.Count;
        return rows * rowHeight;
    }

    private int GetKindOrder(string kind) => Game.Data.Balance.Kinds.FindIndex(other => other.Id == kind);

    // ---------- facts, tokenizer, start ----------

    private void BuildFacts(Panel panel)
    {
        AddFact(panel, 0, "Memory", "One parameter needs 1 KB, so 1M parameters need 1 GB. What fits in the VRAM runs at full speed, the part in the RAM is 5 times slower.", GetMemoryText);
        AddFact(panel, 1, "Speed", "", () =>
        {
            double size = GetChosenSize();
            double slower = size > 0 ? Game.GetSlowness(size, Game.RunningPcs) : 1;
            return slower > 1.005 ? $"{Ui.Number(slower)} times slower" : "full speed";
        });
        AddFact(panel, 2, "Answers with", "Tokens per second. A good tokenizer puts more letters into every token.", () =>
            $"{Ui.Rate(GetSpeed())} tok/s");
        AddFact(panel, 3, "You wait about", "How long you wait for the answers before you can rate them. Bigger models are better, but slower.", () =>
        {
            double letters = GetSpeed() * GetLettersPerToken(GetTokenizer());
            return letters <= 0 ? "no answers" : $"{Ui.Number(GetAnswerLetters() / letters, GetAnswerLetters() / letters < 10 ? "0.0" : "0")} s per answer";
        });
        AddFact(panel, 4, "Can reach", "How well a model of this size can speak at best.", () =>
            GetChosenSize() > 0 ? Speech.Stages[(int)Speech.GetStage(GetChosenSize()) - 1].Name : "nothing");
        AddFact(panel, 5, "Storage", "A finished model needs as much storage as memory: 1 KB for each parameter.", () =>
            $"{NumberTexts.Memory(GetChosenSize())} of {NumberTexts.Memory(Game.StorageFree)} free");

        Ui.AddTipText(panel, "Tokenizer", "The model gets its own copy. A tokenizer helps most with the texts it was made for.", 20, 214, 19, UiStyle.Text, 600);
        Ui.AddText(panel, "speed with this mix", 200, 215, 194, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        var list = new Section(() => string.Join('|', Game.State.Tokenizers.Select(tokenizer => $"{tokenizer.Id} {tokenizer.Tokens.Count} {string.Join(',', tokenizer.DatasetIds)}")), BuildTokenizers);
        Ui.AddScroll(panel, 20, 248, RightWidth - 28, 364, list);
        _sections.Add(list);

        Label problem = Ui.AddParagraph(panel, "", 20, 622, RightWidth - 40, 17, UiStyle.Bad);
        problem.Size = new Vector2(RightWidth - 40, 60);
        problem.VerticalAlignment = VerticalAlignment.Bottom;
        UiButton start = Ui.AddButton(panel, "Start training", 20, 692, RightWidth - 40, 60, () =>
        {
            if (!Game.StartTraining(GetChosenSize(), _plan.CreateMix(), GetTokenizer()))
            {
                _host.PlaySound("denied");
            }
        }, ButtonLook.Main, 23);
        _updates.Add(() =>
        {
            string? text = GetProblem();
            Ui.Show(problem, text ?? GetHint(), text == null ? UiStyle.SoftText : UiStyle.Bad);
            start.Disabled = text != null;
        });
    }

    private void AddFact(Panel panel, int row, string name, string tip, Func<string> getText)
    {
        float y = 16 + row * 31;
        if (tip.Length > 0)
        {
            Ui.AddTipText(panel, name, tip, 20, y, 19);
        }
        else
        {
            Ui.AddText(panel, name, 20, y, 150, 19, UiStyle.SoftText);
        }

        Label value = Ui.AddText(panel, "", 160, y, RightWidth - 180, 19, null, 600, HorizontalAlignment.Right);
        _updates.Add(() => Ui.Show(value, getText()));
    }

    private void BuildTokenizers(Section section)
    {
        const float height = 66;
        float y = 0;
        foreach (Tokenizer tokenizer in Game.State.Tokenizers)
        {
            UiButton card = Ui.AddButton(section, "", 0, y, RightWidth - 40, height, () => _plan.TokenizerId = tokenizer.Id, ButtonLook.FieldCard);
            Ui.AddText(card, tokenizer.Name, 16, 7, 220, 18, null, 600);
            Ui.AddText(card, tokenizer.Tokens.Count == 0 ? "No tokens yet" : TokenizerPage.GetDatasetNames(Game, tokenizer), 16, 33, 262, 16, UiStyle.SoftText);
            Label speed = Ui.AddText(card, "", 270, 18, 88, 20, null, 600, HorizontalAlignment.Right);
            section.Track(() =>
            {
                card.SetSelected(GetTokenizer() == tokenizer);
                double letters = GetLettersPerToken(tokenizer);
                Ui.Show(speed, $"{Ui.Number(letters, "0.00")}x", letters > 1.005 ? UiStyle.Good : UiStyle.SoftText);
            });
            y += height + 8;
        }

        section.CustomMinimumSize = new Vector2(RightWidth - 40, y);
    }

    private Tokenizer GetTokenizer() => Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _plan.TokenizerId)
        ?? Game.State.Tokenizers.MaxBy(GetLettersPerToken)!;

    private double GetLettersPerToken(Tokenizer tokenizer) => Game.TokenizerRules.MeasureMix(tokenizer.Tokens, _plan.CreateMix());

    private double GetSpeed() => GetChosenSize() > 0 ? Game.GetTokensPerSecond(GetChosenSize(), Game.RunningPcs) : 0;

    /// <summary>Usual length of an answer: small models say less.</summary>
    private double GetAnswerLetters() => Speech.GetStage(Math.Max(Rules.SmallestModel, GetChosenSize())) < 3 ? 160 : 380;

    private string GetMemoryText()
    {
        double size = GetChosenSize();
        if (size <= 0)
        {
            return "nothing";
        }

        double ram = Math.Max(0, 1 - Game.GetVram(Game.RunningPcs) / size);
        return ram < 0.005 ? $"{NumberTexts.Memory(size)} VRAM" : $"{NumberTexts.Memory(size * (1 - ram))} + {NumberTexts.Memory(size * ram)} RAM";
    }

    private string? GetProblem()
    {
        if (Game.State.IsFuseTripped)
        {
            return "No power. Flip the switch at the fuse box beside the garage door.";
        }

        if (Game.StorageFree < Rules.SmallestModel && Game.RunningPcs.Count > 0)
        {
            return "The storage is full. Delete a model or get a bigger SSD.";
        }

        return Game.GetStartProblem(Math.Max(Rules.SmallestModel, GetChosenSize()), _plan.CreateMix());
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
        double size = GetChosenSize();
        double limit = GetLimit();
        double vram = Game.GetVram(Game.RunningPcs);
        _digits.ShowNumber(size);
        _slider.IsLocked = limit < Rules.SmallestModel;
        if (!_slider.IsDragged)
        {
            _slider.Value = _plan.SizeShare;
        }

        _zones.ShowBorder(limit <= vram * 1.001 ? 1 : GetShareOf(vram), KnobSize, NumberTexts.Memory(vram), NumberTexts.Memory(Game.GetRam(Game.RunningPcs)));
        string reason = GetLimitReason();
        Ui.Show(_limitText, limit < Rules.SmallestModel ? reason == "memory" ? "no running PC" : $"not enough {reason}" : $"at most {NumberTexts.Parameters(limit)}, limited by {reason}");
        foreach (Action update in _updates)
        {
            update();
        }
    }
}
