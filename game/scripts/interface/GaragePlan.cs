using Godot;

namespace TrainYourAI.Game;

/// <summary>A garage seen from above: places for PCs at the wall and racks at the side. Used places are filled.</summary>
public partial class GaragePlan : Control
{
    private const float DoorWidth = 52;

    private readonly Vector2 _room;
    private readonly int _pcPlaces;
    private readonly int _racks;
    private readonly int _usedPcs;
    private readonly int _usedRacks;

    /// <param name="room">Width and depth in the picture.</param>
    public GaragePlan(Vector2 room, int pcPlaces, int racks, int usedPcs, int usedRacks)
    {
        _room = room;
        _pcPlaces = pcPlaces;
        _racks = racks;
        _usedPcs = usedPcs;
        _usedRacks = usedRacks;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public GaragePlan() : this(Vector2.One, 0, 0, 0, 0)
    {
    }

    public override void _Draw()
    {
        Vector2 corner = ((Size - _room) / 2).Round();
        DrawSetTransform(corner);
        float door = (_room.X - DoorWidth) / 2;
        Vector2[] wall =
        [
            new(door, _room.Y), new(0, _room.Y), Vector2.Zero, new(_room.X, 0), _room, new(door + DoorWidth, _room.Y),
        ];
        DrawPolyline(wall, UiStyle.SoftText, 3, true);
        DrawLine(new Vector2(door + 2, _room.Y), new Vector2(door + DoorWidth - 2, _room.Y), UiStyle.Line, 3);
        for (int index = 0; index < _pcPlaces; index++)
        {
            DrawPlace(new Rect2(14 + index * 34, 12, 22, 28), index < _usedPcs);
        }

        for (int index = 0; index < _racks; index++)
        {
            bool isUsed = index < _usedRacks;
            var box = new Rect2(_room.X - 38, _room.Y - 44 - index * 38, 30, 32);
            DrawPlace(box, isUsed);
            for (int line = 0; line < 4; line++)
            {
                float x = box.Position.X + 6 + line * 6;
                DrawLine(new Vector2(x, box.Position.Y + 6), new Vector2(x, box.End.Y - 6), isUsed ? UiStyle.AccentText : UiStyle.SoftText, 2);
            }
        }
    }

    private void DrawPlace(Rect2 box, bool isUsed) =>
        DrawStyleBox(UiStyle.GetBox(isUsed ? UiStyle.Accent : UiStyle.Raised, 3, isUsed ? UiStyle.Accent : UiStyle.SoftText, 1), box);
}
