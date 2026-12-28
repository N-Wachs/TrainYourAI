using Godot;

namespace TrainYourAI.Game;

/// <summary>How a focus looks in the choice for RSI.</summary>
public enum FocusLook
{
    /// <summary>Not chosen.</summary>
    Off,
    /// <summary>Not chosen by itself, but everything is practised.</summary>
    All,
    On,
}

/// <summary>A focus that RSI may practise. Crossed out if the model in training does not have it.</summary>
public partial class FocusChip : UiButton
{
    public const float Height = 28;

    private const int TextSize = 16;

    public FocusChip(string name, FocusLook look, bool isSkipped, Action action) : base("", action, ButtonLook.Quiet, TextSize)
    {
        float textWidth = Ui.Measure(name, TextSize) + 2;
        Size = new Vector2(textWidth + 16, Height);
        (Color surface, Color text) = look switch
        {
            FocusLook.On => (UiStyle.Accent, UiStyle.AccentText),
            FocusLook.All => (UiStyle.Raised, UiStyle.Text),
            _ => (UiStyle.Field, UiStyle.SoftText),
        };
        Ui.AddPanel(this, 0, 0, Size.X, Height, isSkipped ? UiStyle.Face : surface, 9, isSkipped ? look == FocusLook.On ? UiStyle.Accent : UiStyle.Line : null);
        Ui.AddText(this, name, 8, 2, textWidth, TextSize, isSkipped ? UiStyle.SoftText : text);
        if (isSkipped)
        {
            AddChild(new ColorRect { Color = UiStyle.SoftText, Position = new Vector2(8, 15), Size = new Vector2(textWidth - 2, 1), MouseFilter = MouseFilterEnum.Ignore });
        }

        MouseEntered += () => Modulate = Disabled ? Colors.White : new Color(1.15f, 1.15f, 1.15f);
        MouseExited += () => Modulate = Colors.White;
    }
}
