using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Language;
using TrainYourAI.Simulation.Texts;
using TrainYourAI.Simulation.Training;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>
/// Make tokenizers. At the left the tokenizers and the models that search for tokens, in the middle a text in which the player
/// searches for pairs or whole words, at the right all known tokens.
/// </summary>
public partial class TokenizerPage : InterfacePage
{
    private const float ListWidth = 290;
    private const float KnownWidth = 400;
    private const float MainWidth = PageWidth - ListWidth - KnownWidth - 2 * Gap;
    private const float Side = 24;
    private const float Inside = MainWidth - 2 * Side;
    private const float KnownSide = 20;

    private const float CardHeight = 88;
    private const float CardStep = CardHeight + 8;
    private const float SearchRowHeight = 45;
    private const int VisibleSearches = 3;

    /// <summary>A shorter list needs neither a search field nor sorting.</summary>
    private const int SmallListCount = 12;

    private readonly Section _list;
    private readonly ScrollContainer _listScroll;
    private readonly Section _listButtons;
    private readonly Panel _searchPanel;
    private readonly Section _searches;
    private readonly Section _head;
    private readonly Section _tools;
    private readonly Section _sources;
    private readonly ScrollContainer _sourceScroll;
    private readonly Section _hunt;
    private readonly TokenPaper _paper;
    private readonly LineEdit _searchField;
    private readonly Section _sorts;
    private readonly TokenList _tokens;
    private readonly Label _noTokens;
    private readonly Label _foot;

    private int _selectedId;

    /// <summary>A guest waits for a new tokenizer with a higher number than this one.</summary>
    private int? _newestId;
    private bool _isChoosingTexts;
    private bool _marksWords;
    private string? _note;
    private TokenPage? _page;
    private TokenSort _sort = TokenSort.MostUsed;
    private int _uselessCount;

    /// <summary>What the list of tokens shows at the moment, it is only sorted again when something of it changes.</summary>
    private (int Tokenizer, int Count, string? Last, object? Shares, TokenSort Sort, string Search) _shown;

    public TokenizerPage(PcInterface host) : base(host)
    {
        _list = new Section(GetListKey, BuildList);
        _listScroll = Ui.AddScroll(this, 0, 0, ListWidth + 12, CardHeight, _list);
        _listButtons = new Section(() => $"{Game.State.Tokenizers.Count} {Selected.Id}", BuildListButtons);
        AddChild(_listButtons);
        _searchPanel = Ui.AddPanel(this, 0, 0, ListWidth, 100);
        _searches = new Section(GetSearchesKey, BuildSearches);
        _searchPanel.AddChild(_searches);

        Panel main = Ui.AddPanel(this, ListWidth + Gap, 0, MainWidth, PageHeight);
        _head = new Section(() => "", BuildHead);
        main.AddChild(_head);
        _tools = new Section(() => $"{Selected.Id} {_isChoosingTexts} {_marksWords} {Game.CanMarkWords} {string.Join(',', Selected.DatasetIds)} {Game.State.DatasetIds.Count}", BuildTools);
        main.AddChild(_tools);
        _paper = new TokenPaper(ClickText)
        {
            Position = new Vector2(Side - TokenPaper.Edge, 130 - TokenPaper.Edge), Size = new Vector2(Inside + 2 * TokenPaper.Edge, 532 + 2 * TokenPaper.Edge),
        };
        main.AddChild(_paper);
        _sources = new Section(() => $"{_isChoosingTexts} {Selected.Id} {string.Join(',', Selected.DatasetIds)} {Game.State.DatasetIds.Count}", BuildSources);
        _sourceScroll = Ui.AddScroll(main, Side, 126, Inside + 16, PageHeight - 126 - 16, _sources);
        _hunt = new Section(GetHuntKey, BuildHunt) { Position = new Vector2(Side, PageHeight - 20 - 76) };
        main.AddChild(_hunt);

        Panel known = Ui.AddPanel(this, PageWidth - KnownWidth, 0, KnownWidth, PageHeight);
        Ui.AddText(known, "Tokens", KnownSide, 14, 200, 19, null, 600);
        _searchField = CreateSearchField();
        known.AddChild(_searchField);
        _searchField.Size = new Vector2(KnownWidth - 2 * KnownSide, 42);
        _sorts = new Section(() => $"{IsSmallList} {_sort} {_uselessCount}", BuildSorts) { Position = new Vector2(KnownSide, 103) };
        known.AddChild(_sorts);
        _tokens = new TokenList(KnownWidth - KnownSide - 8, DeleteToken) { Position = new Vector2(KnownSide, 143) };
        known.AddChild(_tokens);
        _noTokens = Ui.AddText(known, "Your tokens appear here.", KnownSide, 54, 340, 17, UiStyle.SoftText);
        _foot = Ui.AddText(known, "", KnownSide, 734, KnownWidth - 2 * KnownSide, 16, UiStyle.SoftText);
    }

    private enum TokenSort
    {
        MostUsed,
        Longest,
        Newest,
        NeverUsed,
    }

    private Tokenizer Selected => Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _selectedId) ?? Game.State.Tokenizers[0];

    private bool IsFull => Game.GetFreeSlots(Selected) <= 0;

    private bool IsSmallList => Selected.Tokens.Count < SmallListCount;

    /// <summary>"Children's Books" or "Children's Books + 2".</summary>
    public static string GetDatasetNames(Rules game, Tokenizer tokenizer)
    {
        string first = game.Data.GetDataset(tokenizer.DatasetIds[0]).Name;
        return tokenizer.DatasetIds.Count == 1 ? first : $"{first} + {tokenizer.DatasetIds.Count - 1}";
    }

    public void ChooseTokenizer(Tokenizer tokenizer) => Select(tokenizer);

    public override void Open() => _searchField.ReleaseFocus();

    public override string Selection => $"{GetPlaceName(Selected)} {(_isChoosingTexts ? "view:texts" : GetModeName(_marksWords))}";

    private static string GetPlaceName(Tokenizer tokenizer) => $"tokenizer:{tokenizer.Id}";

    private static string GetModeName(bool marksWords) => marksWords ? "~mode:word" : "~mode:pair";

    public override void Refresh()
    {
        if (_newestId is { } newestId && Game.State.Tokenizers.Find(tokenizer => tokenizer.Id > newestId) is { } created)
        {
            _newestId = null;
            SelectNew(created);
        }

        TokenPage page = Game.OpenTokenPage(Selected);
        if (page != _page)
        {
            if (_page != null)
            {
                _page.Clicked -= OnClicked;
                _page.Completed -= OnCompleted;
            }

            _page = page;
            _note = null;
            page.Clicked += OnClicked;
            page.Completed += OnCompleted;
            _paper.ShowPage(page);
        }

        _marksWords &= Game.CanMarkWords;
        PlaceLeftSide();
        _list.Refresh();
        _listButtons.Refresh();
        _searches.Refresh();
        _head.Refresh();
        _tools.Refresh();
        _sources.Refresh();
        _sourceScroll.Visible = _isChoosingTexts;
        _hunt.Refresh();
        _paper.Visible = !_isChoosingTexts;
        _paper.MarksWords = _marksWords;
        _paper.Refresh();
        RefreshTokens();
        _sorts.Refresh();
    }

    private static string CountTokens(int count) => $"{Ui.Number(count, "N0")} token{(count == 1 ? "" : "s")}";

    private static string CountSlots(int count) => $"{Ui.Number(count, "N0")} slot{(count == 1 ? "" : "s")}";

    private string GetDatasetTip(Tokenizer tokenizer)
    {
        const int most = 12;
        string names = string.Join(", ", tokenizer.DatasetIds.Take(most).Select(id => Game.Data.GetDataset(id).Name));
        return tokenizer.DatasetIds.Count > most ? $"{names} and {tokenizer.DatasetIds.Count - most} more" : names;
    }

    private void OnClicked(bool isHit)
    {
        Host.PlaySound(isHit ? "token_hit" : "token_wrong");
        Host.RefreshSoon();
    }

    private void OnCompleted(string token)
    {
        Host.PlaySound("token_done");
        _paper.Celebrate(token);
        Host.RefreshSoon();
    }

    // ---------- tokenizers ----------

    private string GetListKey() => $"{Game.TokenLimit} " + string.Join('|', Game.State.Tokenizers.Select(tokenizer =>
        $"{tokenizer.Id} {tokenizer.Tokens.Count} {Game.GetUsedSlots(tokenizer)} {tokenizer.Tokens.LastOrDefault()} {string.Join(',', tokenizer.DatasetIds)}"));

    private void BuildList(Section section)
    {
        float y = 0;
        foreach (Tokenizer tokenizer in Game.State.Tokenizers)
        {
            UiButton card = Ui.AddButton(section, "", 0, y, ListWidth, CardHeight, () => Select(tokenizer), ButtonLook.Card, radius: 16, place: GetPlaceName(tokenizer));
            Ui.AddText(card, tokenizer.Name, 16, 9, 150, 19, null, 600);
            int used = Game.GetUsedSlots(tokenizer);
            Ui.AddText(card, CountSlots(used), 160, 11, 114, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            Ui.AddText(card, GetDatasetNames(Game, tokenizer), 16, 35, ListWidth - 32, 16, UiStyle.SoftText);
            double speed = Game.GetTokenizerSpeed(tokenizer);
            Ui.AddText(card, GetSpeedText(speed), 16, 57, ListWidth - 32, 16, speed > 1.005 ? UiStyle.Good : UiStyle.SoftText, 600);
            Ui.SetTip(card, $"{CountTokens(tokenizer.Tokens.Count)} ({CountSlots(used)} of {Ui.Number(Game.TokenLimit, "N0")}). {GetDatasetTip(tokenizer)}");
            section.Track(() => card.SetSelected(tokenizer == Selected));
            y += CardStep;
        }

        section.CustomMinimumSize = new Vector2(ListWidth, y - 8);
    }

    private static string GetSpeedText(double speed) => speed > 1.005 ? $"{Ui.Number(speed, "0.00")}x faster" : "no effect yet";

    /// <summary>The search box takes only what it needs, and the tokenizer list uses all remaining height.</summary>
    private void PlaceLeftSide()
    {
        List<Pc> machines = GetSearchingMachines();
        bool hasModels = Game.State.Models.Count > 0;
        const float side = 16;
        const float buttonHeight = 42;
        float contentHeight = machines.Count > 0
            ? Math.Min(machines.Count, VisibleSearches) * SearchRowHeight
            : 48;
        float searchHeight = 48 + contentHeight + (hasModels ? buttonHeight + 16 : 0) + side;
        float availableList = PageHeight - searchHeight - 62;
        float fullList = Game.State.Tokenizers.Count * CardStep - 8;
        float height = Math.Max(CardHeight, Math.Min(fullList, availableList));

        if (Math.Abs(_listScroll.Size.Y - height) < 0.5f && Math.Abs(_searchPanel.Size.Y - searchHeight) < 0.5f && _searchPanel.Position.Y > 0)
        {
            return;
        }

        _listScroll.Size = new Vector2(ListWidth + 12, height);
        _listButtons.Position = new Vector2(0, height + 10);
        _searchPanel.Position = new Vector2(0, height + 62);
        _searchPanel.Size = new Vector2(ListWidth, PageHeight - height - 62);
    }

    private void BuildListButtons(Section section)
    {
        const float width = (ListWidth - 16) / 3;
        bool isFull = Game.State.Tokenizers.Count >= Rules.MaxTokenizers;
        UiButton create = Ui.AddButton(section, "New", 0, 0, width, 42, () => SelectNew(Game.CreateTokenizer()), ButtonLook.Normal, 17);
        UiButton copy = Ui.AddButton(section, "Copy", width + 8, 0, width, 42, () => SelectNew(Game.CopyTokenizer(Selected)), ButtonLook.Normal, 17);
        UiButton delete = Ui.AddButton(section, "Delete", 2 * (width + 8), 0, width, 42, () =>
        {
            int index = Game.State.Tokenizers.IndexOf(Selected);
            Game.DeleteTokenizer(Selected);
            Select(Game.State.Tokenizers[Math.Max(0, index - 1)]);
        }, ButtonLook.Normal, 17);
        create.Disabled = copy.Disabled = isFull;
        delete.Disabled = Game.State.Tokenizers.Count < 2;
        delete.ConfirmText = "Sure?";
        Ui.SetTip(create, isFull ? $"There is only room for {Rules.MaxTokenizers} tokenizers." : "Start with an empty one, for example for other texts.");
        Ui.SetTip(copy, "Copy the chosen one with all its tokens.");
        Ui.SetTip(delete, "Models that were made with it keep their own copy.");
    }

    private void Select(Tokenizer tokenizer)
    {
        if (tokenizer.Id != _selectedId)
        {
            _searchField.Text = "";
            _tokens.ScrollToTop();
        }

        _selectedId = tokenizer.Id;
        _isChoosingTexts = false;
        _note = null;
    }

    private void SelectNew(Tokenizer? tokenizer)
    {
        if (tokenizer == null && Game.IsCopy)
        {
            // The host creates it, it comes with one of the next updates.
            _newestId = Game.State.Tokenizers.Max(other => other.Id);
            return;
        }

        if (tokenizer == null)
        {
            Host.PlaySound("denied");
            return;
        }

        Select(tokenizer);
        _listScroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, 100_000);
    }

    // ---------- searches of the models ----------

    private List<Pc> GetSearchingMachines() =>
        [.. Game.State.Pcs.Where(pc =>
            (pc.Job.Type == MachineJobType.TokenSearch && Game.GetSearchTokenizer(pc) == Selected && Game.GetJobModel(pc) != null)
            || (pc.Job.Type == MachineJobType.TokenOptimize && Game.GetOptimizeTokenizer(pc) == Selected))];

    /// <summary>A free machine, best of all one that can hold a finished model.</summary>
    private Pc? FindFreeMachine() => Game.State.Pcs.Where(Game.IsFree)
        .OrderByDescending(pc => Game.State.Models.Any(model => Game.GetTokenSearchProblem(model, pc) == null)).FirstOrDefault();

    private string GetSearchesKey()
    {
        List<Pc> machines = GetSearchingMachines();
        string jobs = string.Join(',', machines.Select(pc => $"{Game.GetMachineName(pc)} {pc.Job.Type} {pc.Job.ModelId}"));
        return $"{Selected.Id} {jobs} {Game.State.Models.Count > 0} {FindFreeMachine() != null} {_searchPanel.Size.Y}";
    }

    private void BuildSearches(Section section)
    {
        const float side = 16;
        const float inside = ListWidth - 2 * side;
        const float buttonHeight = 42;
        bool hasModels = Game.State.Models.Count > 0;
        Ui.AddTipText(section, "Token search", "Models and CPU optimizers working on this tokenizer.", side, 14, 19, UiStyle.Text, 600);
        List<Pc> machines = GetSearchingMachines();
        if (machines.Count == 0)
        {
            Ui.AddParagraph(section, hasModels ? "No machine works on this tokenizer." : "Assign a CPU optimizer or finished model on the Machines page.", side, 48, inside, 16);
        }
        else
        {
            float listHeight = Math.Min(machines.Count, VisibleSearches) * SearchRowHeight;
            var rows = new Section(() => "", rows => BuildSearchRows(rows, machines));
            Ui.AddScroll(section, side, 48, inside + 12, listHeight, rows);
            section.Track(rows.Refresh);
        }

        if (hasModels)
        {
            Pc? free = FindFreeMachine();
            Ui.AddButton(section, free != null ? "Start a search" : "Open Machines", side, _searchPanel.Size.Y - side - buttonHeight, inside, buttonHeight, () =>
            {
                if (free != null)
                {
                    Host.OpenMachine(free);
                }
                else
                {
                    Host.OpenPage(InterfacePageId.Machines);
                }
            }, ButtonLook.Normal, 17);
        }
    }

    private void BuildSearchRows(Section section, List<Pc> machines)
    {
        const float width = ListWidth - 32;
        float y = 0;
        foreach (Pc pc in machines)
        {
            bool isOptimize = pc.Job.Type == MachineJobType.TokenOptimize;
            AiModel? model = isOptimize ? null : Game.GetJobModel(pc);
            var row = new Control { Position = new Vector2(0, y), Size = new Vector2(width, SearchRowHeight), MouseFilter = MouseFilterEnum.Pass };
            section.AddChild(row);
            Label state = Ui.AddText(row, "", width - 110, 1, 110, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            Ui.AddText(row, isOptimize ? "CPU Optimize" : model!.Name, 0, 0, width - 116, 17, isOptimize ? UiStyle.Violet : null, 600);
            UiBar bar = Ui.AddBar(row, 0, 28, width, 7, isOptimize ? UiStyle.Violet : UiStyle.Teal);
            bar.IsTimer = true;
            section.Track(() =>
            {
                bool isPaused = Game.IsRunning(pc) && Game.GetJobProblem(pc) != null;
                Ui.Show(state, !Game.IsRunning(pc) ? "switched off" : isPaused ? "paused" : Game.GetMachineName(pc));
                if (isOptimize)
                {
                    double seconds = Game.GetTokenOptimizeSeconds(pc);
                    bar.Value = isPaused || !Game.IsRunning(pc) ? 0 : pc.Job.Seconds / seconds;
                    Ui.SetTip(row, FormattableString.Invariant($"{Game.GetMachineName(pc)}: CPU optimizer ({seconds:0} s per pass). Swapped so far: {pc.Job.Found}"));
                }
                else
                {
                    double seconds = Game.GetTokenSearchSeconds(model!, pc);
                    int maxTokens = Game.GetMaxTokensPerAttempt();
                    string multi = maxTokens > 1 ? $", up to {maxTokens} tokens per attempt" : "";
                    bar.Value = isPaused || !Game.IsRunning(pc) ? 0 : pc.Job.Seconds / seconds;
                    Ui.SetTip(row, $"{Game.GetMachineName(pc)}: {(Game.GetJobProblem(pc) is { } problem ? $"{problem}. " : "")}One attempt takes {MachineTexts.GetAttempt(Game, model!, pc)}{multi}, {Ui.Percent(Game.GetTokenSearchChance(model!))} token quality. Found so far: {pc.Job.Found}");
                }
            });
            y += SearchRowHeight;
        }

        section.CustomMinimumSize = new Vector2(width, y);
    }

    // ---------- head ----------

    private void BuildHead(Section section)
    {
        Label count = Ui.AddDisplay(section, "", Side, 11, 160, 44);
        TipLabel limit = Ui.AddTipText(section, "of 8 slots", "More VRAM and RAM in all your machines add more tokenizer slots. Very common tokens take up to 20 slots; rare ones take 1.", 100, 20, 19);
        Panel genBadge = Ui.AddPanel(section, 250, 16, 136, 26, new Color(UiStyle.Accent, 0.14f), 8);
        Label genText = Ui.AddText(genBadge, "", 0, 2, 136, 14, UiStyle.Accent, 600, HorizontalAlignment.Center);
        genBadge.MouseFilter = MouseFilterEnum.Pass;
        UiBar bar = Ui.AddBar(section, 100, 49, 100);
        Label speed = Ui.AddDisplay(section, "", MainWidth - Side - 220, 12, 220, 26, UiStyle.Good, HorizontalAlignment.Right);
        speed.MouseFilter = MouseFilterEnum.Pass;
        Ui.SetTip(speed, "How much faster a model answers with this tokenizer, if it learns from the same texts.");
        Label letters = Ui.AddText(section, "", MainWidth - Side - 220, 46, 220, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
        TokenizerGen? shownGen = null;
        section.Track(() =>
        {
            int used = Game.GetUsedSlots(Selected);
            Ui.Show(count, Ui.Number(used, "N0"));
            Ui.Show(limit, $"of {CountSlots(Game.TokenLimit)}");
            float x = Side + Ui.MeasureDisplay(count.Text, 44) + 13;
            limit.Position = new Vector2(x, limit.Position.Y);
            limit.Size = new Vector2(Ui.Measure(limit.Text, 19) + 2, limit.Size.Y);

            genBadge.Position = new Vector2(limit.Position.X + limit.Size.X + 10, 17);
            if (shownGen != Game.TokenizerGen)
            {
                shownGen = Game.TokenizerGen;
                ShowGen(genBadge, genText, Game.TokenizerGen);
            }

            bar.Position = new Vector2(x, bar.Position.Y);
            bar.Size = new Vector2(Math.Max(60, MainWidth - Side - 210 - x), bar.Size.Y);
            bar.Value = (double)used / Math.Max(1, Game.TokenLimit);
            bar.SetColor(IsFull ? UiStyle.Gold : UiStyle.Accent);
            double value = Game.GetTokenizerSpeed(Selected);
            Ui.Show(speed, GetSpeedText(value), value > 1.005 ? UiStyle.Good : UiStyle.SoftText);
            Ui.Show(letters, $"{Ui.Number(value, "0.00")} l/tok - {CountTokens(Selected.Tokens.Count)}");
        });
    }

    private static void ShowGen(Panel badge, Label text, TokenizerGen gen)
    {
        Color color = gen switch
        {
            TokenizerGen.Macro => UiStyle.Violet,
            TokenizerGen.Phrase => UiStyle.Teal,
            _ => UiStyle.SoftText,
        };
        string name = TokenizerRules.GetGenName(gen);
        float width = Ui.Measure(name, 14, 600) + 18;
        badge.Size = new Vector2(width, 26);
        badge.AddThemeStyleboxOverride("panel", UiStyle.GetBox(new Color(color, 0.16f), 8));
        text.Size = new Vector2(width, 22);
        Ui.Show(text, name, color);
        Ui.SetTip(badge, gen switch
        {
            TokenizerGen.Macro => "Gen 3 Macro BPE unlocked: tokens can merge up to 4 words across spaces.",
            TokenizerGen.Phrase => $"Gen 2 Phrase BPE unlocked: tokens can merge up to 2 words across spaces. Gen 3 Macro unlocks at {Ui.Number(TokenizerRules.MacroGenLimit, "N0")} slots.",
            _ => $"Gen 1 Subword BPE: letters, subwords and single words. Gen 2 Phrase BPE unlocks at {Ui.Number(TokenizerRules.PhraseGenLimit, "N0")} slots.",
        });
    }

    private void BuildTools(Section section)
    {
        const float y = 80;
        if (_isChoosingTexts)
        {
            Ui.AddText(section, "A model answers fastest when its tokenizer knows the same texts it learns from.", Side, y + 4, Inside - 80, 17, UiStyle.SoftText);
            Ui.AddButton(section, "Done", MainWidth - Side - 70, y, 70, 32, () => _isChoosingTexts = false, ButtonLook.Main, 17);
            return;
        }

        const float pairWidth = 60;
        const float wordWidth = 122;
        Panel modes = Ui.AddPanel(section, Side, y, pairWidth + wordWidth + 12, 39, UiStyle.Field, 12);
        UiButton pair = Ui.AddButton(modes, "Pair", 4, 4, pairWidth, 31, () => ChooseMode(false), ButtonLook.Quiet, 17, place: GetModeName(false));
        UiButton word = Ui.AddButton(modes, "Whole word", 8 + pairWidth, 4, wordWidth, 31, () => ChooseMode(true), ButtonLook.Quiet, 17, place: GetModeName(true));
        pair.SetSelected(!_marksWords);
        word.SetSelected(_marksWords);
        if (!Game.CanMarkWords)
        {
            word.Disabled = true;
            word.Modulate = new Color(1, 1, 1, 0.6f);
            Ui.SetTip(word, $"From a limit of {Rules.WordMarkLimit} slots on you can mark a whole word with one click.");
        }

        float right = MainWidth - Side - 96;
        Ui.AddButton(section, "New text", right, y + 3, 96, 32, ShowNewText, ButtonLook.Normal, 17);
        if (Game.State.DatasetIds.Count > 1)
        {
            right -= 12 + 112;
            Ui.AddButton(section, "Other texts", right, y + 3, 112, 32, () => _isChoosingTexts = true, ButtonLook.Normal, 17);
        }

        float x = Side + modes.Size.X + 14;
        Label names = Ui.AddText(section, GetDatasetNames(Game, Selected), x, y + 8, right - 12 - x, 16, UiStyle.SoftText);
        names.MouseFilter = MouseFilterEnum.Pass;
        Ui.SetTip(names, GetDatasetTip(Selected));
    }

    private void BuildSources(Section section)
    {
        if (!_isChoosingTexts)
        {
            return;
        }

        List<string> kinds = [.. Game.Data.Balance.Kinds.Select(kind => kind.Id)];
        var chips = new List<Control>();
        foreach (Dataset dataset in Game.State.DatasetIds.Select(Game.Data.GetDataset).OrderBy(dataset => kinds.IndexOf(dataset.Kind)).ThenBy(dataset => dataset.Supports))
        {
            bool isUsed = Selected.DatasetIds.Contains(dataset.Id);
            var chip = new DatasetChip(dataset, () => Game.ToggleTokenizerDataset(Selected, dataset.Id), isUsed);
            Ui.SetTip(chip, DatasetChip.GetKindName(Game.Data, dataset) + (isUsed && Selected.DatasetIds.Count == 1 ? ". At least one is needed, click another one first." : ""));
            section.AddChild(chip);
            chips.Add(chip);
        }

        section.CustomMinimumSize = new Vector2(Inside, Ui.Flow(chips, 0, 0, Inside, 8, 8));
    }

    // ---------- search by hand ----------

    private void ClickText(TokenPlace place)
    {
        if (_page is not { } page)
        {
            return;
        }

        _note = null;
        if (page.Target != null || !_marksWords)
        {
            Game.ClickToken(place);
            if (page.TooExpensive is var (tok, cost, free))
            {
                _note = $"\"{tok}\" costs {CountSlots(cost)}, only {Ui.Number(Math.Max(0, free), "N0")} free.";
            }
        }
        else if (!Game.ClickWord(place))
        {
            if (page.TooExpensive is var (tok, cost, free))
            {
                _note = $"\"{tok}\" costs {CountSlots(cost)}, only {Ui.Number(Math.Max(0, free), "N0")} free.";
            }
            else
            {
                string word = string.Concat(page.Words[place.Word]);
                _note = IsFull ? null : word.Length == 1 ? "A single letter is always known." : $"\"{word}\" is already one token.";
            }

            Host.PlaySound("denied");
        }
    }

    private void ChooseMode(bool marksWords)
    {
        _marksWords = marksWords;
        _note = null;
        _page?.Cancel();
    }

    private void ShowNewText()
    {
        _note = null;
        _page?.ShowNewText();
    }

    private string GetHuntKey()
    {
        if (_isChoosingTexts || _page == null)
        {
            return "";
        }

        return _page.Target != null ? $"search {_page.Pair} {_page.IsPhrasePair} {_page.MarkedWord}"
            : $"free {_note} {_page.Selected != null} {IsFull} {_page.LastCompleted} {_marksWords} {Selected.Tokens.Count == 0} {Game.TokenizerGen}";
    }

    private void BuildHunt(Section section)
    {
        if (_isChoosingTexts || _page is not { } page)
        {
            return;
        }

        const float height = 76;
        const float side = 18;
        Ui.AddPanel(section, 0, 0, Inside, height, UiStyle.Field, 14, UiStyle.Line);
        if (page.Target != null)
        {
            BuildProgress(section, page, side);
            return;
        }

        float x = side;
        (string text, Color color) = GetHuntText(page);
        if (page is { Selected: null, LastCompleted: { } last } && !IsFull && _note == null)
        {
            x += AddToken(section, last.Token, x, 300) + 14;
        }

        Ui.AddText(section, text, x, 25, Inside - x - side, 18, color);
    }

    private (string Text, Color Color) GetHuntText(TokenPage page)
    {
        if (IsFull)
        {
            return (Game.TokenLimit >= Game.Data.Balance.Tokens.MaxLimit
                ? "No tokenizer can have more slots. Delete tokens on the right to make room."
                : "This tokenizer is full. Delete tokens on the right, or get more VRAM and RAM.", UiStyle.Gold);
        }

        if (_note != null)
        {
            return (_note, UiStyle.Gold);
        }

        string text = page.Selected != null ? "Now click a neighbour to make a pair."
            : page.LastCompleted is { } done ? $"found {(done.Count == 1 ? "once" : $"{done.Count} times")}, it is a token now."
            : _marksWords ? "Click a word that you see often and that is not one piece yet."
            : Game.TokenizerGen >= TokenizerGen.Phrase ? "Click two neighbours or two adjacent words to merge them into a phrase."
            : Selected.Tokens.Count == 0 ? "Click two neighbours that you see often in this text."
            : "Click two neighbours that you see often in this text. Tokens can grow longer, too.";
        return (text, UiStyle.SoftText);
    }

    /// <summary>What the player searches for and how many places are found.</summary>
    private void BuildProgress(Section section, TokenPage page, float side)
    {
        const float comboWidth = 90;
        const float cancelWidth = 124;
        float right = side;
        if (page.Pair is { } pair)
        {
            right += AddToken(section, pair.First, right, 130);
            Ui.AddText(section, "+", right, 25, 26, 18, UiStyle.SoftText, 400, HorizontalAlignment.Center);
            right += 26;
            right += AddToken(section, pair.Second, right, 130);
        }
        else
        {
            right += AddToken(section, page.Target!, right, 280);
        }

        int cost = Game.GetTokenCost(Selected, page.Target!);
        string costNote = cost > 1 ? $" ({CountSlots(cost)})" : "";
        right += 16;
        float barWidth = Inside - side - cancelWidth - comboWidth - 8 - right;
        Label progress = Ui.AddText(section, "", right, 14, barWidth + 40, 18);
        UiBar bar = Ui.AddBar(section, right, 47, barWidth, 8);
        Label combo = Ui.AddText(section, "", Inside - side - cancelWidth - comboWidth - 4, 24, comboWidth, 18, UiStyle.Gold, 600, HorizontalAlignment.Center);
        combo.MouseFilter = MouseFilterEnum.Pass;
        Ui.SetTip(combo, "Four quick hits in a row find one more place for free.");
        Ui.AddButton(section, "Another one", Inside - side - cancelWidth, 17, cancelWidth, 42, page.Cancel, ButtonLook.Normal, 17);
        section.Track(() =>
        {
            int all = page.Hits + page.OpenPlaces;
            int needed = (int)Math.Ceiling(all * TokenPage.SnapShare - 1e-9);
            Ui.Show(progress, $"{(barWidth < 230 ? "Find it again." : "Find the other places.")} {page.Hits} of {needed}{costNote}");
            bar.Value = (double)page.Hits / Math.Max(1, needed);
            Ui.Show(combo, page.Combo > 1 ? $"Combo {page.Combo}" : "");
        });
    }

    private static float AddToken(Control parent, string token, float x, float maxWidth)
    {
        const int textSize = 21;
        var chip = new TokenChip(token, textSize, maxWidth) { Position = new Vector2(x, (76 - TokenChip.GetHeight(textSize)) / 2) };
        parent.AddChild(chip);
        return chip.Size.X;
    }

    // ---------- known tokens ----------

    private LineEdit CreateSearchField()
    {
        var field = new LineEdit
        {
            PlaceholderText = "Search a token",
            Position = new Vector2(KnownSide, 51),
            ContextMenuEnabled = false,
            CaretBlink = true,
        };
        field.AddThemeFontOverride("font", UiStyle.GetFont(400));
        field.AddThemeFontSizeOverride("font_size", 18);
        field.AddThemeColorOverride("font_color", UiStyle.Text);
        field.AddThemeColorOverride("font_placeholder_color", UiStyle.SoftText);
        field.AddThemeColorOverride("caret_color", UiStyle.Text);
        field.AddThemeColorOverride("selection_color", new Color(UiStyle.Accent, 0.4f));
        StyleBoxFlat box = UiStyle.CreateBox(UiStyle.Field, 10, 14, 4);
        box.SetBorderWidthAll(1);
        box.BorderColor = UiStyle.Line;
        field.AddThemeStyleboxOverride("normal", box);
        var focus = (StyleBoxFlat)box.Duplicate();
        focus.DrawCenter = false;
        focus.SetBorderWidthAll(2);
        focus.BorderColor = UiStyle.Accent;
        field.AddThemeStyleboxOverride("focus", focus);
        field.TextChanged += _ =>
        {
            _tokens.ScrollToTop();
            Host.RefreshSoon();
        };
        field.TextSubmitted += _ => field.ReleaseFocus();
        return field;
    }

    private void BuildSorts(Section section)
    {
        if (IsSmallList)
        {
            return;
        }

        const int size = 16;
        (TokenSort Sort, string Name)[] sorts =
        [
            (TokenSort.MostUsed, "Most used"), (TokenSort.Longest, "Longest"), (TokenSort.Newest, "Newest"),
            (TokenSort.NeverUsed, $"Never used {Ui.Number(_uselessCount, "N0")}"),
        ];
        float[] widths = [.. sorts.Select(entry => Ui.Measure(entry.Name, size) + 14)];
        float gap = (KnownWidth - 2 * KnownSide - widths.Sum()) / (sorts.Length - 1);
        float x = 0;
        for (int index = 0; index < sorts.Length; index++)
        {
            (TokenSort sort, string name) = sorts[index];
            UiButton button = Ui.AddButton(section, name, x, 0, widths[index], 30, () =>
            {
                _sort = sort;
                _tokens.ScrollToTop();
            }, ButtonLook.Quiet, size);
            button.SetSelected(sort == _sort);
            if (sort == TokenSort.NeverUsed)
            {
                Ui.SetTip(button, "Longer tokens always win against these. A model replaces them when the tokenizer is full.");
            }

            x += widths[index] + gap;
        }
    }

    private void RefreshTokens()
    {
        Tokenizer tokenizer = Selected;
        bool isSmall = IsSmallList;
        if (isSmall)
        {
            _sort = TokenSort.MostUsed;
            _searchField.Text = "";
        }

        string search = _searchField.Text.Trim();
        IReadOnlyDictionary<string, double> shares = Game.GetTokenShares(tokenizer);
        var now = (tokenizer.Id, tokenizer.Tokens.Count, tokenizer.Tokens.LastOrDefault(), shares.Count > 0 ? (object)shares : null, _sort, search);
        if (now == _shown)
        {
            ShowFoot(search);
            return;
        }

        _shown = now;
        _uselessCount = tokenizer.Tokens.Count(token => shares.TryGetValue(token, out double share) && share <= 0);
        _searchField.Visible = !isSmall;
        _tokens.Position = new Vector2(KnownSide, isSmall ? 50 : 143);
        _tokens.SetHeight(724 - _tokens.Position.Y);
        _tokens.ShowTokens(SortTokens(tokenizer, shares, search));
        _noTokens.Visible = tokenizer.Tokens.Count == 0;
        ShowFoot(search);
    }

    private List<(string Token, double? Share, int Cost)> SortTokens(Tokenizer tokenizer, IReadOnlyDictionary<string, double> shares, string search)
    {
        List<string> tokens = tokenizer.Tokens;
        // Backwards, so the newest ones come first wherever nothing else decides.
        IEnumerable<(string Token, double? Share, int Cost)> found = Enumerable.Range(1, tokens.Count).Select(back => tokens[^back])
            .Where(token => token.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(token => (token, shares.TryGetValue(token, out double share) ? share : (double?)null, Game.GetTokenCost(tokenizer, token)));
        return
        [
            .. _sort switch
            {
                TokenSort.MostUsed => found.OrderByDescending(entry => entry.Share ?? 0),
                TokenSort.Longest => found.OrderByDescending(entry => entry.Token.Length).ThenByDescending(entry => entry.Share ?? 0),
                TokenSort.NeverUsed => found.Where(entry => entry.Share <= 0),
                _ => found,
            },
        ];
    }

    private void ShowFoot(string search)
    {
        int all = Selected.Tokens.Count;
        int left = Game.GetFreeSlots(Selected);
        bool isFiltered = search.Length > 0 || _sort == TokenSort.NeverUsed;
        Ui.Show(_foot, !isFiltered ? left > 0 ? $"Room for {CountSlots(left)} more" : "Full"
            : _tokens.Count > 0 ? $"{Ui.Number(_tokens.Count, "N0")} of {CountTokens(all)}"
            : search.Length > 0 ? "No token with these letters." : "Every token is used.");
    }

    private void DeleteToken(string token)
    {
        Game.DeleteToken(Selected, token);
        _note = null;
        Host.RefreshSoon();
    }
}
