using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// A list for thousands of tokens. Only the visible rows exist, while scrolling they move on to the next tokens.
/// </summary>
public partial class TokenList : ScrollContainer
{
    private const float ScrollBarWidth = 14;
    private const int ShortestGrabber = 40;

    private readonly Control _content;
    private readonly List<TokenRow> _rows = [];
    private readonly Action<string> _deleted;
    private IReadOnlyList<(string Token, double? Share, int Cost)> _tokens = [];
    private string? _marked;

    /// <param name="deleted">The player has clicked "Delete" on a marked token.</param>
    public TokenList(float width, Action<string> deleted)
    {
        _deleted = deleted;
        Size = new Vector2(width, 0);
        HorizontalScrollMode = ScrollMode.Disabled;
        _content = new Control { MouseFilter = MouseFilterEnum.Pass };
        AddChild(_content);
        GetVScrollBar().ValueChanged += _ => ShowRows();
        KeepGrabberLong("grabber", "4a5260");
        KeepGrabberLong("grabber_highlight", "5d6676");
        KeepGrabberLong("grabber_pressed", "6b7585");
    }

    public TokenList() : this(0, _ => { })
    {
    }

    public int Count => _tokens.Count;

    public void ShowTokens(IReadOnlyList<(string Token, double? Share, int Cost)> tokens)
    {
        _tokens = tokens;
        _content.CustomMinimumSize = new Vector2(Size.X - ScrollBarWidth, tokens.Count * TokenRow.Height);
        ShowRows();
    }

    public void SetHeight(float height)
    {
        if (Size.Y != height)
        {
            Size = new Vector2(Size.X, height);
            ShowRows();
        }
    }

    public void ScrollToTop()
    {
        _marked = null;
        ScrollVertical = 0;
        ShowRows();
    }

    /// <summary>Every row takes each n-th token, so scrolling only changes the rows that come into view.</summary>
    private void ShowRows()
    {
        int count = Mathf.CeilToInt(Size.Y / TokenRow.Height) + 1;
        while (_rows.Count < count)
        {
            var row = new TokenRow(Size.X - ScrollBarWidth, Mark, _deleted);
            _content.AddChild(row);
            _rows.Add(row);
        }

        // The scroll bar only learns the new length in the next frame.
        int first = Math.Clamp((int)(GetVScrollBar().Value / TokenRow.Height), 0, Math.Max(0, _tokens.Count - 1));
        for (int index = first; index < first + _rows.Count; index++)
        {
            TokenRow row = _rows[index % _rows.Count];
            row.Visible = index < _tokens.Count;
            if (row.Visible)
            {
                (string token, double? share, int cost) = _tokens[index];
                row.Position = new Vector2(0, index * TokenRow.Height);
                row.ShowToken(token, share, cost, token == _marked);
            }
        }
    }

    /// <summary>With thousands of tokens the grabber would only be a thin line. Its margins are its shortest length.</summary>
    private void KeepGrabberLong(string style, string color) =>
        GetVScrollBar().AddThemeStyleboxOverride(style, UiStyle.CreateBox(new Color(color), 5, 0, ShortestGrabber / 2));

    private void Mark(string token)
    {
        _marked = token;
        PcInterface.Find(this)?.PlaySound("click");
        ShowRows();
    }
}
