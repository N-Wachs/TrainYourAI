using Godot;
using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Language;
using Rules = TrainYourAI.Simulation.Game;

namespace TrainYourAI.Game;

/// <summary>Make tokenizers: search for letters that often stand next to each other.</summary>
public partial class TokenizerPage : InterfacePage
{
    private const float ListWidth = 290;
    private const float MainWidth = PageWidth - ListWidth - Gap;
    private const float Side = 24;
    private const float Inside = MainWidth - 2 * Side;

    private readonly Section _list;
    private readonly Section _listButtons;
    private readonly Section _head;
    private readonly Section _sources;
    private readonly Section _hunt;
    private readonly Section _tokens;
    private readonly TokenPaper _paper;

    private int _selectedId;
    private bool _isChoosingTexts;
    private string? _tokenToDelete;
    private TokenPage? _page;

    public TokenizerPage(PcInterface host) : base(host)
    {
        _list = new Section(GetListKey, BuildList);
        Ui.AddScroll(this, 0, 0, ListWidth + 12, PageHeight - 62, _list);
        _listButtons = new Section(() => $"{Game.State.Tokenizers.Count} {Selected.Id}", BuildListButtons) { Position = new Vector2(0, PageHeight - 46) };
        AddChild(_listButtons);

        Panel main = Ui.AddPanel(this, ListWidth + Gap, 0, MainWidth, PageHeight);
        _head = new Section(() => $"{Selected.Id}", BuildHead);
        main.AddChild(_head);
        _paper = new TokenPaper(place => Game.ClickToken(place)) { Position = new Vector2(Side, 134), Size = new Vector2(Inside, 440) };
        main.AddChild(_paper);
        _sources = new Section(() => $"{Selected.Id} {_isChoosingTexts} {string.Join(',', Selected.DatasetIds)} {Game.State.DatasetIds.Count}", BuildSources);
        main.AddChild(_sources);
        _hunt = new Section(GetHuntKey, BuildHunt) { Position = new Vector2(Side, 580) };
        main.AddChild(_hunt);
        _tokens = new Section(() => $"{Selected.Id} {_tokenToDelete} {string.Join(' ', Selected.Tokens)}", BuildTokens);
        Ui.AddScroll(main, Side, 668, Inside + 12, 88, _tokens);
    }

    private Tokenizer Selected => Game.State.Tokenizers.Find(tokenizer => tokenizer.Id == _selectedId) ?? Game.State.Tokenizers[0];

    private bool IsFull => Selected.Tokens.Count >= Game.TokenLimit;

    /// <summary>"Children's Books" or "Children's Books + 2".</summary>
    public static string GetDatasetNames(Rules game, Tokenizer tokenizer)
    {
        string first = game.Data.GetDataset(tokenizer.DatasetIds[0]).Name;
        return tokenizer.DatasetIds.Count == 1 ? first : $"{first} + {tokenizer.DatasetIds.Count - 1}";
    }

    public void ChooseTokenizer(Tokenizer tokenizer) => Select(tokenizer);

    public override void Refresh()
    {
        TokenPage page = Game.OpenTokenPage(Selected);
        if (page != _page)
        {
            if (_page != null)
            {
                _page.Clicked -= OnClicked;
                _page.Completed -= OnCompleted;
            }

            _page = page;
            page.Clicked += OnClicked;
            page.Completed += OnCompleted;
            _paper.ShowPage(page);
        }

        _list.Refresh();
        _listButtons.Refresh();
        _head.Refresh();
        _sources.Refresh();
        _hunt.Refresh();
        _tokens.Refresh();
        _paper.Visible = !_isChoosingTexts;
        _paper.Refresh();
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

    // ---------- list ----------

    private string GetListKey() => string.Join('|', Game.State.Tokenizers.Select(tokenizer => $"{tokenizer.Id} {tokenizer.Tokens.Count} {string.Join(',', tokenizer.DatasetIds)}"));

    private void BuildList(Section section)
    {
        const float height = 88;
        float y = 0;
        foreach (Tokenizer tokenizer in Game.State.Tokenizers)
        {
            UiButton card = Ui.AddButton(section, "", 0, y, ListWidth, height, () => Select(tokenizer), ButtonLook.Card, radius: 16);
            Ui.AddText(card, tokenizer.Name, 16, 9, 170, 19, null, 600);
            Ui.AddText(card, $"{tokenizer.Tokens.Count} token{(tokenizer.Tokens.Count == 1 ? "" : "s")}", 170, 11, 104, 16, UiStyle.SoftText, 400, HorizontalAlignment.Right);
            Ui.AddText(card, GetDatasetNames(Game, tokenizer), 16, 35, ListWidth - 32, 16, UiStyle.SoftText);
            double speed = Game.GetTokenizerSpeed(tokenizer);
            Ui.AddText(card, speed > 1.005 ? $"{Ui.Number(speed, "0.00")}x faster" : "no effect yet", 16, 57, ListWidth - 32, 16, speed > 1.005 ? UiStyle.Good : UiStyle.SoftText, 600);
            Ui.SetTip(card, string.Join(", ", tokenizer.DatasetIds.Select(id => Game.Data.GetDataset(id).Name)));
            section.Track(() => card.SetSelected(tokenizer == Selected));
            y += height + 8;
        }

        section.CustomMinimumSize = new Vector2(ListWidth, y);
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
        _selectedId = tokenizer.Id;
        _tokenToDelete = null;
        _isChoosingTexts = false;
    }

    private void SelectNew(Tokenizer? tokenizer)
    {
        if (tokenizer == null)
        {
            Host.PlaySound("denied");
            return;
        }

        Select(tokenizer);
    }

    // ---------- page ----------

    private void BuildHead(Section section)
    {
        Label count = Ui.AddDisplay(section, "", Side, 8, 130, 44);
        Label limit = Ui.AddTipText(section, "of 10 tokens", "More VRAM and RAM in your PCs make room for more tokens: about 10 more for every tenfold of memory.", 100, 27, 19);
        UiBar bar = Ui.AddBar(section, 272, 32, 400, 14);
        Label speed = Ui.AddDisplay(section, "", 700, 15, 200, 28, UiStyle.Good, HorizontalAlignment.Right);
        Ui.SetTip(speed, "How much faster a model answers with this tokenizer, if it learns from the same texts.");
        speed.MouseFilter = MouseFilterEnum.Pass;
        Ui.AddButton(section, "New text", MainWidth - Side - 150, 14, 150, 46, () => _page?.ShowNewText());
        section.Track(() =>
        {
            int tokens = Selected.Tokens.Count;
            Ui.Show(count, tokens.ToString());
            Ui.Show(limit, $"of {Game.TokenLimit} tokens");
            limit.Position = new Vector2(Side + UiStyle.DisplayFont.GetStringSize(count.Text, HorizontalAlignment.Left, -1, 44).X + 10, 27);
            bar.Value = (double)tokens / Game.TokenLimit;
            bar.SetColor(IsFull ? UiStyle.Gold : UiStyle.Accent);
            double letters = Game.GetTokenizerSpeed(Selected);
            Ui.Show(speed, letters > 1.005 ? $"{Ui.Number(letters, "0.00")}x faster" : "no effect yet", letters > 1.005 ? UiStyle.Good : UiStyle.SoftText);
        });
    }

    private void BuildSources(Section section)
    {
        Ui.AddText(section, "Texts from", Side, 84, 90, 17, UiStyle.SoftText);
        List<Dataset> owned = [.. Game.State.DatasetIds.Select(Game.Data.GetDataset)];
        if (!_isChoosingTexts)
        {
            float x = Side + 98;
            float end = MainWidth - Side - (owned.Count > 1 ? 160 : 0);
            int shown = 0;
            foreach (Dataset dataset in owned.Where(dataset => Selected.DatasetIds.Contains(dataset.Id)))
            {
                var chip = new DatasetChip(Game.Data, dataset, () => _isChoosingTexts = true, false);
                if (x + chip.Size.X > end - 100)
                {
                    chip.Free();
                    Ui.AddText(section, $"and {Selected.DatasetIds.Count - shown} more", x, 84, 100, 17, UiStyle.SoftText);
                    break;
                }

                chip.Position = new Vector2(x, 78);
                chip.Disabled = owned.Count == 1;
                section.AddChild(chip);
                x += chip.Size.X + 8;
                shown++;
            }

            if (owned.Count > 1)
            {
                Ui.AddButton(section, "Other texts", MainWidth - Side - 150, 76, 150, 40, () => _isChoosingTexts = true, ButtonLook.Normal, 17);
            }

            return;
        }

        Ui.AddText(section, "A model answers fastest when its tokenizer knows the same texts it learns from.", Side + 98, 84, 760, 17, UiStyle.SoftText);
        Ui.AddButton(section, "Done", MainWidth - Side - 150, 76, 150, 40, () => _isChoosingTexts = false, ButtonLook.Main, 17);
        var chips = new List<Control>();
        foreach (Dataset dataset in owned)
        {
            bool isUsed = Selected.DatasetIds.Contains(dataset.Id);
            var chip = new DatasetChip(Game.Data, dataset, () => Game.ToggleTokenizerDataset(Selected, dataset.Id), isUsed);
            Ui.SetTip(chip, DatasetChip.GetKindName(Game.Data, dataset) + (isUsed && Selected.DatasetIds.Count == 1 ? ". At least one is needed, click another one first." : ""));
            section.AddChild(chip);
            chips.Add(chip);
        }

        Ui.Flow(chips, Side, 140, Inside, 10, 10);
    }

    // ---------- hunt ----------

    private string GetHuntKey()
    {
        if (_isChoosingTexts || _page == null)
        {
            return "";
        }

        return _page.Pair is { } pair ? $"pair {pair.First} {pair.Second}" : $"free {_page.Selected != null} {IsFull} {_page.LastCompleted?.Token} {Selected.Tokens.Count == 0}";
    }

    private void BuildHunt(Section section)
    {
        if (_isChoosingTexts || _page is not { } page)
        {
            return;
        }

        const float height = 76;
        Ui.AddPanel(section, 0, 0, Inside, height, UiStyle.Field, 12);
        if (page.Pair is not { } pair)
        {
            string text = page.Selected != null ? "Now click a neighbour to make a pair."
                : IsFull ? "This tokenizer is full. Delete a token, or get more VRAM and RAM."
                : page.LastCompleted is { } done ? $"found {done.Count} times, it is a token now. Look for the next pair."
                : Selected.Tokens.Count == 0 ? "Click two neighbours that you see often in this text, for example t and h."
                : "Click two neighbours that you see often in this text. Tokens can grow longer, too.";
            float x = 20;
            if (page is { Selected: null, LastCompleted: { } last } && !IsFull)
            {
                x += AddToken(section, last.Token, 20, 19) + 14;
            }

            Ui.AddText(section, text, x, 25, Inside - x - 20, 19, IsFull && page.Selected == null ? UiStyle.Gold : UiStyle.SoftText);
            return;
        }

        float right = 20 + AddToken(section, pair.First, 20, 19);
        Ui.AddText(section, "+", right, 24, 30, 19, UiStyle.SoftText, 400, HorizontalAlignment.Center);
        right += 30 + AddToken(section, pair.Second, right + 30, 19) + 24;
        float barWidth = Inside - right - 330;
        Label progress = Ui.AddText(section, "", right, 14, barWidth, 19);
        UiBar bar = Ui.AddBar(section, right, 47, barWidth, 8);
        Label combo = Ui.AddText(section, "", Inside - 316, 24, 130, 21, UiStyle.Gold, 600, HorizontalAlignment.Center);
        combo.MouseFilter = MouseFilterEnum.Pass;
        Ui.SetTip(combo, "Four quick hits in a row find one more place for free.");
        Ui.AddButton(section, "Another pair", Inside - 168, 16, 150, 44, page.Cancel);
        section.Track(() =>
        {
            int all = page.Hits + page.OpenPlaces;
            int needed = (int)Math.Ceiling(all * 0.8 - 1e-9);
            Ui.Show(progress, $"Find the other places. {page.Hits} of {needed}");
            bar.Value = (double)page.Hits / Math.Max(1, needed);
            Ui.Show(combo, page.Combo > 1 ? $"Combo {page.Combo}" : "");
        });
    }

    private static float AddToken(Control parent, string token, float x, float y)
    {
        float width = UiStyle.CodeFont.GetStringSize(token, HorizontalAlignment.Left, -1, 23).X + 24;
        Panel panel = Ui.AddPanel(parent, x, y, width, 38, UiStyle.GetTokenColor(token), 9);
        Label label = Ui.AddText(panel, token, 0, 3, width, 23, UiStyle.TokenText, 600, HorizontalAlignment.Center);
        label.AddThemeFontOverride("font", UiStyle.CodeFont);
        return width;
    }

    // ---------- known tokens ----------

    private void BuildTokens(Section section)
    {
        var chips = new List<Control>();
        foreach (string token in Selected.Tokens)
        {
            bool isMarked = token == _tokenToDelete;
            var chip = new TokenChip(token, isMarked, () =>
            {
                if (isMarked)
                {
                    Game.DeleteToken(Selected, token);
                }

                _tokenToDelete = isMarked ? null : token;
            });
            Ui.SetTip(chip, isMarked ? "Click again to delete it." : "Click to delete this token.");
            section.AddChild(chip);
            chips.Add(chip);
        }

        float height = Ui.Flow(chips, 0, 0, Inside, 7, 7);
        if (chips.Count == 0)
        {
            Ui.AddText(section, "Your tokens appear here.", 0, 8, Inside, 17, UiStyle.SoftText);
            height = 40;
        }

        section.CustomMinimumSize = new Vector2(Inside, height);
    }
}
