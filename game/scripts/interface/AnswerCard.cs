using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// One answer of the model. It appears token by token and can be clicked when it is complete.
/// Optionally every word can be clicked instead.
/// </summary>
public partial class AnswerCard : Control
{
    public const int LargestText = 20;
    public const int SmallestText = 15;

    private const float Margin = 20;
    private const float LineShare = 1.45f;
    private const int WordSize = 21;
    private const float WordHeight = 38;
    private const float WordRow = 45;
    private const float WordPadding = 7;
    private const float WordGap = 5;

    private readonly PcInterface _host;
    private readonly string _text;
    private readonly TokenPainter _painter;
    private readonly bool _isCode;
    private readonly Action? _clicked;
    private readonly int _fontSize;
    private readonly List<(Rect2 Box, string Word, int Start)> _words = [];
    private Action<int>? _wordClicked;
    private Label _label = null!;
    private int _tokens;
    private int _letters;
    private bool _showsTokens;
    private bool _isReady;
    private bool _isHovered;
    private bool _isChosen;
    private int _hoveredWord = -1;
    private int _chosenWord = -1;
    private int _place;
    private double _blink;

    public AnswerCard(PcInterface host, string text, IReadOnlyList<string> tokens, bool isCode, int fontSize, Action? clicked)
    {
        _host = host;
        _painter = new TokenPainter(tokens, FindLetterBox);
        _text = text;
        _isCode = isCode;
        _clicked = clicked;
        _fontSize = fontSize;
        MouseEntered += () => SetHovered(true);
        MouseExited += () => SetHovered(false);
    }

    public bool IsLocked { get; set; }

    /// <summary>The height a card needs for the complete text, so nothing moves while the model writes.</summary>
    public static float GetNeededHeight(string text, float width, bool isCode, int fontSize)
    {
        Font font = GetFont(isCode);
        const TextServer.LineBreakFlag breaks = TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive;
        float height = font.GetMultilineStringSize(text, HorizontalAlignment.Left, width - 2 * Margin, fontSize, -1, breaks).Y;
        float lines = Mathf.Round(height / font.GetHeight(fontSize));
        return lines * (Mathf.Ceil(font.GetHeight(fontSize)) + GetLineSpace(isCode, fontSize)) + 2 * Margin;
    }

    public static float GetWordsHeight(string text, float width) => PlaceWords(text, width)[^1].Box.End.Y + Margin;

    public override void _Ready()
    {
        _label = Ui.AddParagraph(this, _text, Margin, Margin - 2, Size.X - 2 * Margin, _fontSize, UiStyle.Text);
        _label.AddThemeFontOverride("font", GetFont(_isCode));
        _label.AddThemeConstantOverride("line_spacing", GetLineSpace(_isCode, _fontSize));
        _label.Size = new Vector2(Size.X - 2 * Margin, Size.Y - 2 * Margin + 4);
        _label.VerticalAlignment = VerticalAlignment.Top;
        _label.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping;
        _label.VisibleCharacters = 0;
    }

    /// <summary>Every word can be clicked instead of the whole card.</summary>
    public void ShowWords(Action<int> wordClicked)
    {
        _wordClicked = wordClicked;
        _label.Visible = false;
        _words.AddRange(PlaceWords(_text, Size.X));
    }

    /// <summary>Where a word lies, for tests.</summary>
    public Vector2 GetWordCenter(int word) => _words[word].Box.GetCenter();

    public void ShowTokens(double written, bool isReady)
    {
        int tokens = (int)written;
        if (tokens != _tokens)
        {
            _tokens = tokens;
            _letters = _painter.CountLetters(tokens);
            _label.VisibleCharacters = _letters;
            QueueRedraw();
        }

        if (isReady != _isReady)
        {
            _isReady = isReady;
            MouseDefaultCursorShape = isReady && _clicked != null ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
        }
    }

    /// <param name="place">1 is the best, 0 shows none.</param>
    public void ShowPlace(int place)
    {
        _place = place;
        QueueRedraw();
    }

    public void Leave(bool isChosen, double seconds)
    {
        _isChosen = isChosen;
        QueueRedraw();
        Tween tween = CreateTween().SetParallel();
        tween.TweenProperty(this, "modulate:a", 0f, isChosen ? seconds : seconds * 0.5).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        if (isChosen)
        {
            tween.TweenProperty(this, "position:y", Position.Y - 34, seconds).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        }
    }

    public override void _Process(double delta)
    {
        double before = _blink;
        _blink = (_blink + delta) % 1;
        if (_letters < _text.Length && before < 0.5 != _blink < 0.5)
        {
            QueueRedraw();
        }

        if (_showsTokens != _host.ShowsTokens)
        {
            _showsTokens = _host.ShowsTokens;
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (IsLocked)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion && _words.Count > 0)
        {
            int word = _isReady ? FindWord(motion.Position) : -1;
            if (word != _hoveredWord)
            {
                _hoveredWord = word;
                MouseDefaultCursorShape = word >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
                QueueRedraw();
            }
        }
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click && _isReady)
        {
            if (_words.Count > 0)
            {
                _chosenWord = FindWord(click.Position);
                if (_chosenWord >= 0)
                {
                    _wordClicked!(_chosenWord);
                }
            }
            else
            {
                _clicked?.Invoke();
            }
        }
    }

    public override void _Draw()
    {
        bool isMarked = _isChosen || _place > 0;
        bool isHovered = _isHovered && _isReady && _clicked != null;
        Color? edge = isMarked && _clicked != null ? UiStyle.Accent : isHovered ? UiStyle.SoftText : null;
        DrawStyleBox(UiStyle.GetBox(isHovered ? new Color("2d343f") : UiStyle.Raised, 20, edge, edge == null ? 0 : 3), new Rect2(Vector2.Zero, Size));
        if (_showsTokens)
        {
            _painter.Draw(this, _tokens);
        }

        if (_words.Count > 0)
        {
            DrawWords();
        }
        else if (_letters < _text.Length && _blink < 0.5)
        {
            DrawCaret();
        }

        if (_place > 0)
        {
            const float radius = 19;
            var center = new Vector2(Size.X - 26, 0);
            DrawStyleBox(UiStyle.GetBox(UiStyle.Accent, (int)radius), new Rect2(center - Vector2.One * radius, Vector2.One * radius * 2));
            DrawText(UiStyle.DisplayFont, _place.ToString(), center, 23, UiStyle.AccentText);
        }
    }

    private void DrawWords()
    {
        for (int index = 0; index < _words.Count; index++)
        {
            (Rect2 box, string word, int start) = _words[index];
            int visible = Math.Clamp(_letters - start, 0, word.Length);
            if (visible == 0)
            {
                continue;
            }

            Color? color = index == _chosenWord ? UiStyle.Accent : index == _hoveredWord ? UiStyle.RaisedHover.Lightened(0.08f) : null;
            if (color is { } filled)
            {
                DrawStyleBox(UiStyle.GetBox(filled, 9), box);
            }

            Font font = UiStyle.GetFont(400);
            float baseline = box.Position.Y + (box.Size.Y - font.GetHeight(WordSize)) / 2 + font.GetAscent(WordSize);
            DrawString(font, new Vector2(box.Position.X + WordPadding, baseline), word[..visible], HorizontalAlignment.Left, -1, WordSize, index == _chosenWord ? UiStyle.AccentText : UiStyle.Text);
            if (visible < word.Length && _blink < 0.5)
            {
                float x = box.Position.X + WordPadding + Ui.Measure(word[..visible], WordSize) + 3;
                DrawRect(new Rect2(x, box.Position.Y + 8, WordSize * 0.45f, WordSize), UiStyle.Accent);
            }
        }
    }

    /// <summary>The block behind the last letter while the model writes.</summary>
    private void DrawCaret()
    {
        var position = new Vector2(Margin, Margin - 2);
        if (_letters > 0)
        {
            Rect2 last = _label.GetCharacterBounds(_letters - 1);
            position += new Vector2(last.End.X + 3, last.Position.Y);
        }

        DrawRect(new Rect2(position + new Vector2(0, 4), new Vector2(_fontSize * 0.45f, _fontSize)), UiStyle.Accent);
    }

    private void DrawText(Font font, string text, Vector2 center, int size, Color color)
    {
        Vector2 box = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        DrawString(font, new Vector2(center.X - box.X / 2, center.Y - box.Y / 2 + font.GetAscent(size)), text, HorizontalAlignment.Left, -1, size, color);
    }

    private Rect2 FindLetterBox(int letter)
    {
        if (_words.Count == 0)
        {
            Rect2 box = _label.GetCharacterBounds(letter);
            return new Rect2(box.Position + _label.Position, box.Size);
        }

        (Rect2 wordBox, string word, int start) = _words.FindLast(entry => entry.Start <= letter);
        int index = letter - start;
        if (index >= word.Length)
        {
            return default;
        }

        float left = Ui.Measure(word[..index], WordSize);
        return new Rect2(wordBox.Position.X + WordPadding + left, wordBox.Position.Y + 4, Ui.Measure(word[..(index + 1)], WordSize) - left, wordBox.Size.Y - 8);
    }

    private int FindWord(Vector2 position) => _words.FindIndex(word => word.Box.Grow(2).HasPoint(position));

    private void SetHovered(bool isHovered)
    {
        _isHovered = isHovered;
        if (!isHovered)
        {
            _hoveredWord = -1;
        }

        QueueRedraw();
    }

    private static Font GetFont(bool isCode) => isCode ? UiStyle.CodeFont : UiStyle.GetFont(400);

    private static int GetLineSpace(bool isCode, int fontSize) =>
        Math.Max(0, Mathf.RoundToInt(fontSize * LineShare - Mathf.Ceil(GetFont(isCode).GetHeight(fontSize))));

    private static List<(Rect2 Box, string Word, int Start)> PlaceWords(string text, float width)
    {
        var words = new List<(Rect2, string, int)>();
        float x = Margin - WordPadding;
        float y = Margin - 6;
        int start = 0;
        foreach (string word in text.Split(' '))
        {
            float wordWidth = Ui.Measure(word, WordSize) + 2 * WordPadding;
            if (x + wordWidth > width - Margin + WordPadding)
            {
                x = Margin - WordPadding;
                y += WordRow;
            }

            words.Add((new Rect2(x, y, wordWidth, WordHeight), word, start));
            x += wordWidth + WordGap;
            start += word.Length + 1;
        }

        return words;
    }
}
