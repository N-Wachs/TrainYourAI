using Godot;

namespace TrainYourAI.Game;

/// <summary>A small filled circle.</summary>
public partial class UiDot : Control
{
    private readonly Color _color;

    public UiDot(Color color)
    {
        _color = color;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw() => DrawCircle(Size / 2, Size.X / 2, _color, true, -1, true);
}
