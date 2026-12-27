using Godot;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Game;

/// <summary>
/// The text of the tokenizer with its letters to click. Every word keeps the width it has in single letters,
/// so nothing jumps away while searching.
/// </summary>
public partial class TokenPaper : Control
{
    private const float LetterWidth = 30;
    private const float LetterGap = 2;
    private const float WordGap = 18;
    private const float CellHeight = 37;
    private const float RowHeight = 44;
    private const int TextSize = 23;
    private const double PopSeconds = 0.3;

    private readonly Action<TokenPlace> _clicked;
    private readonly List<(Rect2 Box, TokenPlace Place, string Token)> _cells = [];
    private readonly Dictionary<TokenPlace, double> _pops = [];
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

    /// <summary>Where a token is drawn, for tests.</summary>
    public IReadOnlyList<(Rect2 Box, TokenPlace Place, string Token)> Cells => _cells;

    public void ShowPage(TokenPage page)
    {
        _page = page;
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
        bool isSelected = _page!.Selected == place;
        bool isWrong = _page.Wrong == place && _wrongAge < 0.35;
        bool isNeighbour = _page.Selected is { } selected && selected.Word == place.Word && Math.Abs(selected.Index - place.Index) == 1;
        bool isToken = token.Length > 1;
        Color color = isWrong ? UiStyle.Bad : isSelected ? UiStyle.Gold : isToken ? UiStyle.GetTokenColor(token) : UiStyle.Raised;
        if (token == _celebrated && _celebrationAge < 0.8)
        {
            color = color.Lerp(Colors.White, 0.7f * (1 - (float)_celebrationAge / 0.8f));
        }

        Color? edge = isNeighbour ? UiStyle.Gold : _hovered == place ? UiStyle.SoftText : null;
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
        Vector2 textSize = font.GetStringSize(token, HorizontalAlignment.Left, -1, TextSize);
        Color textColor = isSelected ? UiStyle.GoldText : isToken || isWrong ? UiStyle.TokenText : UiStyle.Text;
        DrawString(font, new Vector2(-textSize.X / 2, -textSize.Y / 2 + font.GetAscent(TextSize)), token, HorizontalAlignment.Left, -1, TextSize, textColor);
        DrawSetTransform(Vector2.Zero);
    }

    private void Arrange()
    {
        _cells.Clear();
        float x = 0;
        float y = 2;
        for (int word = 0; word < _page!.Words.Count; word++)
        {
            List<string> tokens = _page.Words[word];
            float wordWidth = tokens.Sum(token => token.Length) * LetterWidth - LetterGap;
            if (x > 0 && x + wordWidth > Size.X)
            {
                x = 0;
                y += RowHeight;
            }

            for (int index = 0; index < tokens.Count; index++)
            {
                float width = tokens[index].Length * LetterWidth;
                _cells.Add((new Rect2(x, y, width - LetterGap, CellHeight), new TokenPlace(word, index), tokens[index]));
                x += width;
            }

            x += WordGap - LetterGap;
        }
    }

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
