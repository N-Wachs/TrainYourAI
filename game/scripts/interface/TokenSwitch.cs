using Godot;

namespace TrainYourAI.Game;

/// <summary>"Show tokens": colours the tokens in all answers of the AI.</summary>
public partial class TokenSwitch : Control
{
    private const string Title = "Show tokens";
    private const int TextSize = 16;

    private readonly PcInterface _host;
    private float _place;
    private bool _isHovered;

    public TokenSwitch(PcInterface host)
    {
        _host = host;
        _place = host.ShowsTokens ? 1 : 0;
        Size = new Vector2(150, 28);
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => SetHovered(true);
        MouseExited += () => SetHovered(false);
        Ui.SetTip(this, "The tokens the model really writes with, in the colours of its tokenizer.");
    }

    public override void _Process(double delta)
    {
        float target = _host.ShowsTokens ? 1 : 0;
        if (_place != target)
        {
            _place = Mathf.MoveToward(_place, target, (float)delta * 8);
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            _host.ShowsTokens = !_host.ShowsTokens;
            _host.PlaySound("click");
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        Ui.DrawCapsule(this, new Rect2(0, 4, 38, 20), UiStyle.RaisedHover.Lerp(UiStyle.Accent, _place));
        DrawCircle(new Vector2(10 + 18 * _place, 14), 7, UiStyle.Text, true, -1, true);
        Font font = UiStyle.GetFont(400);
        DrawString(font, new Vector2(48, 20), Title, HorizontalAlignment.Left, -1, TextSize, _isHovered ? UiStyle.Text : UiStyle.SoftText);
    }

    private void SetHovered(bool isHovered)
    {
        _isHovered = isHovered;
        QueueRedraw();
    }
}
