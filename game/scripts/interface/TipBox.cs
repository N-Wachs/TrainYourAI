using Godot;

namespace TrainYourAI.Game;

/// <summary>Shows the explanation of the element below the mouse, see <see cref="Ui.SetTip"/>.</summary>
public partial class TipBox : Control
{
    private const int TextSize = 17;
    private const float MaxWidth = 380;

    private readonly Panel _panel;
    private readonly Label _label;

    public TipBox()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _panel = Ui.AddPanel(this, 0, 0, 100, 40, UiStyle.Text, 10);
        _label = Ui.AddParagraph(_panel, "", 12, 7, MaxWidth, TextSize, UiStyle.Background);
        _panel.Visible = false;
    }

    public override void _Process(double delta)
    {
        if (Ui.FindTip(GetViewport().GuiGetHoveredControl()) is not { } tip || !tip.Control.IsVisibleInTree())
        {
            _panel.Visible = false;
            return;
        }

        if (!_panel.Visible || _label.Text != tip.Text)
        {
            float width = Mathf.Min(MaxWidth, Ui.Measure(tip.Text, TextSize) + 2);
            _label.Text = tip.Text;
            _label.Size = new Vector2(width, Ui.GetTextHeight(tip.Text, width, TextSize));
            _panel.Size = _label.Size + new Vector2(24, 15);
            _panel.Visible = true;
        }

        // Positions are compared in the coordinates of the interface, the texture itself can be larger or smaller.
        Rect2 box = GetGlobalTransform().AffineInverse() * tip.Control.GetGlobalRect();
        float top = box.End.Y + 8;
        if (top + _panel.Size.Y > 890)
        {
            top = box.Position.Y - _panel.Size.Y - 8;
        }

        _panel.Position = new Vector2(Mathf.Clamp(box.Position.X, 8, 1592 - _panel.Size.X), Mathf.Max(8, top));
    }
}
