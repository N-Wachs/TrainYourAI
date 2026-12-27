using Godot;

namespace TrainYourAI.Game;

/// <summary>One layer of a model: the height shows how sensitive it is, the width how many bits it has.</summary>
public partial class LayerButton : UiButton
{
    private const double HighestSensitivity = 2.85;
    private const float FootHeight = 44;

    private readonly float _heightShare;
    private int _bits;
    private float _width = 1;

    public LayerButton(double sensitivity, Action action) : base("", action, ButtonLook.FieldCard)
    {
        _heightShare = (float)(0.16 + 0.84 * sensitivity / HighestSensitivity);
    }

    public void ShowBits(int bits)
    {
        if (bits != _bits)
        {
            _bits = bits;
            SetProcess(true);
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        float target = _bits == 16 ? 1 : _bits == 8 ? 0.66f : 0.34f;
        _width = Mathf.Lerp(_width, target, 1 - Mathf.Exp(-16 * (float)delta));
        if (Mathf.Abs(_width - target) < 0.004f)
        {
            _width = target;
            SetProcess(false);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float height = (Size.Y - FootHeight - 4) * _heightShare;
        float width = (Size.X - 8) * _width;
        Color color = _bits == 16 ? UiStyle.Accent : _bits == 8 ? new Color("5d76b4") : UiStyle.Gold;
        DrawStyleBox(UiStyle.GetBox(color, 9), new Rect2((Size.X - width) / 2, Size.Y - FootHeight - height, width, height));
        Font font = UiStyle.GetFont(600);
        string text = _bits.ToString();
        float textWidth = font.GetStringSize(text, HorizontalAlignment.Left, -1, 19).X;
        DrawString(font, new Vector2((Size.X - textWidth) / 2, Size.Y - 15), text, HorizontalAlignment.Left, -1, 19, UiStyle.Text);
    }
}
