using Godot;

namespace TrainYourAI.Game;

/// <summary>A token in the list of all tokens with how much it is used. A marked one shows the button to delete it.</summary>
public partial class TokenRow : Control
{
    public const float Height = 40;

    private const int ChipTextSize = 17;
    private const int TextSize = 16;
    private const float MaxChipWidth = 210;

    private readonly Action<string> _clicked;
    private readonly UiButton _delete;
    private string _token = "";
    private string _shownToken = "";
    private string _text = "";
    private bool _isMarked;
    private bool _isHovered;

    public TokenRow(float width, Action<string> clicked, Action<string> deleted)
    {
        _clicked = clicked;
        Size = new Vector2(width, Height);
        MouseFilter = MouseFilterEnum.Pass;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _delete = Ui.AddButton(this, "Delete", width - 10 - 76, 6, 76, 28, () => deleted(_token), ButtonLook.Danger, TextSize);
        _delete.Visible = false;
        MouseEntered += () => SetHovered(true);
        MouseExited += () => SetHovered(false);
    }

    public TokenRow() : this(0, _ => { }, _ => { })
    {
    }

    /// <param name="share">Share of all letters in the texts, null while it is still being measured.</param>
    public void ShowToken(string token, double? share, bool isMarked)
    {
        string text = share is { } value ? GetUse(value) : "new";
        if (token == _token && text == _text && isMarked == _isMarked)
        {
            return;
        }

        if (token != _token)
        {
            _token = token;
            _shownToken = TokenChip.Shorten(token, ChipTextSize, MaxChipWidth);
        }

        _text = text;
        _isMarked = isMarked;
        _delete.Visible = isMarked;
        Ui.SetTip(this, isMarked ? "" : "Click to delete this token.");
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent inputEvent)
    {
        if (!_isMarked && inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            _clicked(_token);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        if (_isHovered)
        {
            DrawStyleBox(UiStyle.GetBox(UiStyle.Field, 10), new Rect2(Vector2.Zero, Size));
        }

        TokenChip.DrawChip(this, new Vector2(6, (Height - TokenChip.GetHeight(ChipTextSize)) / 2), _shownToken, UiStyle.GetTokenColor(_token), ChipTextSize);
        if (!_isMarked)
        {
            Font font = UiStyle.GetFont(400);
            float baseline = (Height - font.GetHeight(TextSize)) / 2 + font.GetAscent(TextSize);
            DrawString(font, new Vector2(0, baseline), _text, HorizontalAlignment.Right, Size.X - 10, TextSize, UiStyle.SoftText);
        }
    }

    /// <summary>"3.2 % of the texts", rare tokens get one more digit.</summary>
    private static string GetUse(double share) => share <= 0 ? "never used"
        : share < 0.0001 ? "under 0.01 % of the texts"
        : $"{Ui.Number(share * 100, share < 0.00995 ? "0.00" : "0.0")} % of the texts";

    private void SetHovered(bool isHovered)
    {
        _isHovered = isHovered;
        QueueRedraw();
    }
}
