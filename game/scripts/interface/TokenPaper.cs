using Godot;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Game;

/// <summary>
/// The text of the tokenizer with its letters to click. A new token lies where its letters were before,
/// so nothing jumps away while searching.
/// </summary>
public partial class TokenPaper : Control
{
    private const float LetterWidth = 27;
    private const float TokenPadding = 6;
    private const float LetterGap = 2;
    private const float WordGap = 17;
    private const float CellHeight = 37;
    private const float RowHeight = 45;
    private const int TextSize = 23;
    private const float SmallestScale = 0.6f;

    /// <summary>Room around the text for the edge of a word under the mouse.</summary>
    public const float Edge = 3;

    private const double PopSeconds = 0.3;

    private readonly Action<TokenPlace> _clicked;
    private readonly List<(Rect2 Box, TokenPlace Place, string Token)> _cells = [];
    private readonly Dictionary<TokenPlace, double> _pops = [];

    /// <summary>For every word its row and where each of its letters begins, with one more entry for the end.</summary>
    private readonly List<(float Y, float[] Letters)> _places = [];

    private string _text = "";
    private float _scale = 1;
    private TokenPage? _page;
    private int _version = -1;
    private TokenPlace? _hovered;
    private double _wrongAge = 1;
    private string? _celebrated;
    private double _celebrationAge = 1;

    public TokenPaper(Action<TokenPlace> clicked)
    {
        _clicked = clicked;
        ClipContents = true;
        MouseExited += () => SetHovered(null);
    }

    /// <summary>A click marks a whole word, not a single token.</summary>
    public bool MarksWords { get; set; }

    /// <summary>Where a token is drawn, for tests.</summary>
    public IReadOnlyList<(Rect2 Box, TokenPlace Place, string Token)> Cells => _cells;

    public void ShowPage(TokenPage page)
    {
        _page = page;
        _text = "";
        _version = -1;
        _pops.Clear();
        Refresh();
    }

    /// <summary>All places of a new token shine for a moment.</summary>
    public void Celebrate(string token)
    {
        _celebrated = token;
        _celebrationAge = 0;
    }

    public void Refresh()
    {
        if (_page == null || _version == _page.Version)
        {
            return;
        }

        _version = _page.Version;
        foreach (TokenPlace place in _page.Newest)
        {
            _pops.TryAdd(place, 0);
        }

        foreach (TokenPlace old in _pops.Keys.Except(_page.Newest).ToArray())
        {
            _pops.Remove(old);
        }

        _wrongAge = _page.Wrong != null ? 0 : 1;
        Arrange();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        Refresh();
        bool isMoving = _wrongAge < 0.35 || _celebrationAge < 0.8;
        _wrongAge += delta;
        _celebrationAge += delta;
        foreach (TokenPlace place in _pops.Keys.ToArray())
        {
            isMoving |= _pops[place] < PopSeconds;
            _pops[place] += delta;
        }

        if (isMoving)
        {
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            SetHovered(FindPlace(motion.Position));
        }
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click && FindPlace(click.Position) is { } place)
        {
            _clicked(place);
            Refresh();
            SetHovered(FindPlace(click.Position));
            PcInterface.Find(this)?.RefreshSoon();
        }
    }

    public override void _Draw()
    {
        if (_page == null)
        {
            return;
        }

        // Tokens that pop up lie above their neighbours.
        if (IsWordHovered)
        {
            Rect2 word = _cells.Where(cell => cell.Place.Word == _hovered!.Value.Word).Select(cell => cell.Box).Aggregate((all, box) => all.Merge(box));
            DrawStyleBox(UiStyle.GetBox(UiStyle.SoftText, 9), word.Grow(2));
        }

        foreach (var cell in _cells.Where(cell => !_pops.ContainsKey(cell.Place)))
        {
            DrawCell(cell.Box, cell.Place, cell.Token);
        }

        foreach (var cell in _cells.Where(cell => _pops.ContainsKey(cell.Place)))
        {
            DrawCell(cell.Box, cell.Place, cell.Token);
        }
    }

    private void DrawCell(Rect2 box, TokenPlace place, string token)
    {
        bool isSelected = _page!.Selected == place || token.Equals(_page.Target, StringComparison.OrdinalIgnoreCase);
        bool isWrong = _page.Wrong == place && _wrongAge < 0.35;
        bool isNeighbour = _page.Selected is { } selected && _page.AreNeighbours(selected, place);
        bool isToken = token.Length > 1;
        Color color = isWrong ? UiStyle.Bad : isSelected ? UiStyle.Gold : isToken ? UiStyle.GetTokenColor(token) : UiStyle.Raised;
        if (token == _celebrated && _celebrationAge < 0.8)
        {
            color = color.Lerp(Colors.White, 0.7f * (1 - (float)_celebrationAge / 0.8f));
        }

        Color? edge = isNeighbour ? UiStyle.Gold : _hovered == place && !IsWordHovered ? UiStyle.SoftText : null;
        float scale = 1;
        if (_pops.TryGetValue(place, out double age) && age < PopSeconds)
        {
            scale = 1 + 0.3f * Mathf.Pow(1 - (float)(age / PopSeconds), 2);
        }

        if (isWrong)
        {
            box.Position += new Vector2(4 * Mathf.Sin((float)_wrongAge * 45), 0);
        }

        Vector2 center = box.GetCenter();
        DrawSetTransform(center, 0, Vector2.One * scale);
        DrawStyleBox(UiStyle.GetBox(color, 7, edge, edge == null ? 0 : 2), new Rect2(-box.Size / 2, box.Size));
        Font font = UiStyle.CodeFont;
        int size = Mathf.RoundToInt(TextSize * _scale);
        Vector2 textSize = font.GetStringSize(token, HorizontalAlignment.Left, -1, size);
        Color textColor = isSelected ? UiStyle.GoldText : isToken || isWrong ? UiStyle.TokenText : UiStyle.Text;
        DrawString(font, new Vector2(-textSize.X / 2, -textSize.Y / 2 + font.GetAscent(size)), token, HorizontalAlignment.Left, -1, size, textColor);
        DrawSetTransform(Vector2.Zero);
    }

    private bool IsWordHovered => MarksWords && _hovered != null && _page is { Target: null };

    private void Arrange()
    {
        string text = string.Join(' ', _page!.Words.Select(word => string.Concat(word)));
        if (text != _text || _places.Count != _page.Words.Count)
        {
            _text = text;
            _hovered = null;
            PlaceWords();
        }

        // After a token was deleted, its parts may need more room.
        if (!FindCells())
        {
            PlaceWords();
            FindCells();
        }
    }

    /// <summary>All words have to be visible, otherwise the player could not find every place. So long texts become a bit smaller.</summary>
    private void PlaceWords()
    {
        _scale = 1;
        while (TryPlaceWords() > Size.Y && _scale > SmallestScale)
        {
            _scale -= 0.03f;
        }
    }

    /// <summary>Returns the height of the text.</summary>
    private float TryPlaceWords()
    {
        _places.Clear();
        float x = Edge;
        float y = Edge;
        foreach (List<string> tokens in _page!.Words)
        {
            float wordWidth = tokens.Sum(token => GetWidth(token) + LetterGap * _scale) - LetterGap * _scale;
            if (x > Edge && x + wordWidth > Size.X - Edge)
            {
                x = Edge;
                y += RowHeight * _scale;
            }

            var letters = new List<float>();
            foreach (string token in tokens)
            {
                float width = GetWidth(token) + LetterGap * _scale;
                letters.AddRange(Enumerable.Range(0, token.Length).Select(letter => x + width * letter / token.Length));
                x += width;
            }

            _places.Add((y, [.. letters, x]));
            x += (WordGap - LetterGap) * _scale;
        }

        return y + CellHeight * _scale + Edge;
    }

    /// <summary>Returns false if a token does not fit into the place of its letters.</summary>
    private bool FindCells()
    {
        _cells.Clear();
        bool fits = true;
        for (int word = 0; word < _page!.Words.Count; word++)
        {
            (float y, float[] letters) = _places[word];
            int start = 0;
            for (int index = 0; index < _page.Words[word].Count; index++)
            {
                string token = _page.Words[word][index];
                float width = letters[start + token.Length] - letters[start] - LetterGap * _scale;
                fits &= width > GetWidth(token) - 0.5f;
                _cells.Add((new Rect2(letters[start], y, width, CellHeight * _scale), new TokenPlace(word, index), token));
                start += token.Length;
            }
        }

        return fits;
    }

    private float GetWidth(string token) => _scale * (token.Length == 1 ? LetterWidth
        : UiStyle.CodeFont.GetStringSize(token, HorizontalAlignment.Left, -1, TextSize).X + 2 * TokenPadding);

    private TokenPlace? FindPlace(Vector2 position)
    {
        foreach ((Rect2 box, TokenPlace place, _) in _cells)
        {
            if (box.Grow(1).HasPoint(position))
            {
                return place;
            }
        }

        return null;
    }

    private void SetHovered(TokenPlace? place)
    {
        if (place != _hovered)
        {
            _hovered = place;
            MouseDefaultCursorShape = place == null ? CursorShape.Arrow : CursorShape.PointingHand;
            QueueRedraw();
        }
    }
}
