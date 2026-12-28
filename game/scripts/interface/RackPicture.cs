using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>A drawn rack from the front: 5 free bays above, power unit and network unit below.</summary>
public partial class RackPicture : Control
{
    private static readonly Color Frame = new("16191e");
    private static readonly Color Rail = new("3a414c");
    private static readonly Color Hole = new("0b0d10");
    private static readonly Color HoleEdge = new("343a44");
    private static readonly Color Dark = new("14171b");
    private static readonly Color Edge = new("59606b");
    private static readonly Color Metal = new("aeb4bd");
    private static readonly Color Contacts = new("d5a93b");
    private static readonly Color LightOff = new("4a505a");
    private static readonly Color[] BrandColors = [new("5f8f86"), new("b8503f")];
    private static readonly Color[] Bodies = [new("323a3d"), new("2c2325")];

    private readonly PartId?[] _modules;
    private readonly bool _isOn;

    public RackPicture(Pc server, bool isOn)
    {
        _modules = [.. server.Bays, server.Parts.GetValueOrDefault(PartKinds.Psu), server.Parts.GetValueOrDefault(PartKinds.Network)];
        _isOn = isOn;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        float frame = Size.X / 34;
        float gap = Size.Y / 70;
        float split = Size.Y / 26;
        float height = (Size.Y - 2 * frame - 5 * gap - split) / 7;
        DrawStyleBox(UiStyle.GetBox(Frame, 6), new Rect2(Vector2.Zero, Size));
        DrawRect(new Rect2(frame * 0.2f + 1, 6, frame * 0.6f, Size.Y - 12), Rail);
        DrawRect(new Rect2(Size.X - frame * 0.8f - 1, 6, frame * 0.6f, Size.Y - 12), Rail);
        for (int index = 0; index < _modules.Length; index++)
        {
            float y = frame + index * (height + gap) + (index >= Pc.BayCount ? split - gap : 0);
            DrawModule(_modules[index], new Rect2(frame + 4, y, Size.X - 2 * frame - 8, height));
        }
    }

    private void DrawModule(PartId? module, Rect2 box)
    {
        DrawSetTransform(box.Position);
        float width = box.Size.X;
        float height = box.Size.Y;
        float unit = height / 44;
        if (module == null)
        {
            DrawStyleBox(UiStyle.GetBox(Hole, 3, HoleEdge, 1), new Rect2(0, 0, width, height));
            DrawStyleBox(UiStyle.GetBox(new Color("1d2128"), 1), new Rect2(width / 2 - 22, height / 2 - 3 * unit, 44, Math.Max(2, 6 * unit)));
        }
        else
        {
            Color color = BrandColors[module.Brand % BrandColors.Length];
            Color light = _isOn ? UiStyle.Good : LightOff;
            DrawStyleBox(UiStyle.GetBox(Bodies[module.Brand % Bodies.Length], 3, new Color("5a616c"), 1), new Rect2(0, 0, width, height));
            DrawRect(new Rect2(1, 1, 4, height - 2), color);
            DrawRect(new Rect2(12, 8 * unit, 3, 28 * unit), Metal);
            DrawRect(new Rect2(width - 13, 8 * unit, 3, 28 * unit), Metal);
            DrawInside(module.Kind, new Rect2(24, 6 * unit, width - 56, height - 12 * unit), color, light);
            DrawCircle(new Vector2(width - 23, height / 2), Math.Max(2, 2.6f * unit), light, true, -1, true);
        }

        DrawSetTransform(Vector2.Zero);
    }

    private void DrawInside(string kind, Rect2 room, Color color, Color light)
    {
        switch (kind)
        {
            case PartKinds.Gpu:
                // Four graphics cards standing next to each other.
                foreach (Rect2 card in Divide(room, 4, 5))
                {
                    DrawStyleBox(UiStyle.GetBox(color, 1), card);
                    DrawRect(card.GrowIndividual(-3, -1.5f, -3, -1.5f), new Color(Hole, 0.72f));
                    for (int fin = 0; fin < 6; fin++)
                    {
                        DrawRect(new Rect2(card.Position.X + 8 + fin * (card.Size.X - 16) / 5.6f, card.Position.Y + 3, 2, card.Size.Y - 6), new Color(Metal, 0.6f));
                    }
                }

                break;
            case PartKinds.Ram:
                // Memory sticks from their narrow side.
                foreach (Rect2 stick in Divide(room, 18, 4))
                {
                    DrawRect(stick, Dark);
                    DrawRect(new Rect2(stick.Position, stick.Size.X, stick.Size.Y * 0.42f), color);
                    DrawRect(new Rect2(stick.Position.X, stick.End.Y - stick.Size.Y * 0.18f, stick.Size.X, stick.Size.Y * 0.18f), Contacts);
                }

                break;
            case PartKinds.Ssd:
                // Drives in their frames, each one with a handle and a light.
                foreach (Rect2 drive in Divide(room, 6, 5))
                {
                    DrawStyleBox(UiStyle.GetBox(Dark, 1, Edge, 1), drive);
                    DrawRect(new Rect2(drive.Position.X + 4, drive.Position.Y + drive.Size.Y * 0.55f, drive.Size.X - 8, drive.Size.Y * 0.28f), color);
                    DrawRect(new Rect2(drive.Position.X + 4, drive.Position.Y + drive.Size.Y * 0.2f, drive.Size.X * 0.45f, drive.Size.Y * 0.16f), Metal);
                    DrawCircle(new Vector2(drive.End.X - 7, drive.Position.Y + drive.Size.Y * 0.28f), 1.2f, light, true, -1, true);
                }

                break;
            case PartKinds.Cpu:
                // Two coolers with a processor below each of them.
                foreach (Rect2 cooler in Divide(room, 2, 8))
                {
                    DrawRect(cooler, Dark);
                    for (int fin = 0; fin < 5; fin++)
                    {
                        DrawRect(new Rect2(cooler.Position.X + 3, cooler.Position.Y + cooler.Size.Y * (0.1f + fin * 0.18f), cooler.Size.X - 6, cooler.Size.Y * 0.08f), new Color(Metal, 0.65f));
                    }

                    DrawFan(cooler.GetCenter(), cooler.Size.Y * 0.56f, color);
                }

                break;
            case PartKinds.Psu:
                // Two power supplies with a fan and a socket.
                foreach (Rect2 supply in Divide(room, 2, 8))
                {
                    float tall = supply.Size.Y;
                    DrawStyleBox(UiStyle.GetBox(Dark, 1, Edge, 1), supply);
                    DrawFan(new Vector2(supply.Position.X + tall * 0.62f, supply.GetCenter().Y), tall * 0.42f, color);
                    DrawRect(new Rect2(supply.Position.X + tall * 1.35f, supply.Position.Y + tall * 0.42f, Math.Max(0, supply.Size.X - tall * 1.35f - 54), tall * 0.16f), color);
                    DrawStyleBox(UiStyle.GetBox(new Color("2b3038"), 2, Metal, 1), new Rect2(supply.End.X - 42, supply.Position.Y + tall * 0.2f, 28, tall * 0.6f));
                    for (int pin = 0; pin < 3; pin++)
                    {
                        DrawRect(new Rect2(supply.End.X - 36 + pin * 7, supply.Position.Y + tall * 0.4f, 2.5f, tall * 0.2f), Metal);
                    }
                }

                break;
            case PartKinds.Network:
                // Two rows of sockets for the network.
                int number = 0;
                foreach (Rect2 column in Divide(room, 12, 5))
                {
                    for (int row = 0; row < 2; row++)
                    {
                        bool isFree = (number + row * 12) % 5 == 4;
                        var socket = new Rect2(column.Position.X, column.Position.Y + row * column.Size.Y * 0.54f, column.Size.X, column.Size.Y * 0.46f);
                        DrawStyleBox(UiStyle.GetBox(Hole, 0, isFree ? Edge : color, 1), socket);
                        DrawRect(new Rect2(socket.Position.X + socket.Size.X * 0.3f, socket.Position.Y + 1.5f, socket.Size.X * 0.4f, 1.5f), isFree ? LightOff : _isOn ? light : Metal);
                    }

                    number++;
                }

                break;
        }
    }

    private void DrawFan(Vector2 middle, float radius, Color color)
    {
        DrawCircle(middle, radius, Hole, true, -1, true);
        DrawCircle(middle, radius, Edge, false, 1, true);
        for (int blade = 0; blade < 6; blade++)
        {
            DrawLine(middle, middle + Vector2.FromAngle(blade * Mathf.Pi / 3) * radius * 0.8f, new Color("4d545f"), radius * 0.3f, true);
        }

        DrawCircle(middle, radius * 0.27f, color, true, -1, true);
    }

    /// <summary>Equal fields next to each other.</summary>
    private static IEnumerable<Rect2> Divide(Rect2 room, int count, float gap)
    {
        float width = room.Size.X / count;
        for (int index = 0; index < count; index++)
        {
            yield return new Rect2(room.Position.X + index * width, room.Position.Y, width - gap, room.Size.Y);
        }
    }
}
