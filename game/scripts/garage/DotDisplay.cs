using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>Draws a number with glowing dots, like the display panels in train stations.</summary>
public partial class DotDisplay : Control
{
    public const int Rows = 9;

    private const int GlyphHeight = 7;

    private static readonly Color OnColor = new("ff9a26");
    private static readonly Color OffColor = new("1f1811");

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['0'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        ['2'] = ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
        ['3'] = ["01110", "10001", "00001", "00110", "00001", "10001", "01110"],
        ['4'] = ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
        ['5'] = ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
        ['6'] = ["01110", "10000", "10000", "11110", "10001", "10001", "01110"],
        ['7'] = ["11111", "00001", "00010", "00010", "00100", "00100", "00100"],
        ['8'] = ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
        ['9'] = ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
        ['K'] = ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
        ['M'] = ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
        ['B'] = ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
        ['T'] = ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
        ['Q'] = ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
        ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['O'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['N'] = ["10001", "11001", "10101", "10101", "10011", "10001", "10001"],
        ['a'] = ["00000", "00000", "01110", "00001", "01111", "10001", "01111"],
        ['c'] = ["00000", "00000", "01110", "10001", "10000", "10001", "01110"],
        ['e'] = ["00000", "00000", "01110", "10001", "11111", "10000", "01110"],
        ['i'] = ["1", "0", "1", "1", "1", "1", "1"],
        ['o'] = ["00000", "00000", "01110", "10001", "10001", "10001", "01110"],
        ['p'] = ["00000", "00000", "11110", "10001", "11110", "10000", "10000"],
        ['x'] = ["00000", "00000", "10001", "01010", "00100", "01010", "10001"],
        ['.'] = ["0", "0", "0", "0", "0", "0", "1"],
        [','] = ["00", "00", "00", "00", "00", "01", "10"],
        [' '] = ["00", "00", "00", "00", "00", "00", "00"],
    };

    private readonly int _columns;

    public DotDisplay(int columns)
    {
        _columns = columns;
    }

    public DotDisplay() : this(50)
    {
    }

    public string Text { get; private set; } = "";

    public bool IsLit { get; private set; } = true;

    public void Show(string text, bool isLit)
    {
        Text = text;
        IsLit = isLit;
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool[,] dots = new bool[_columns, Rows];
        if (IsLit)
        {
            WriteText(dots);
        }

        DrawRect(new Rect2(Vector2.Zero, Size), new Color("060504"));
        float step = Size.X / _columns;
        for (int column = 0; column < _columns; column++)
        {
            for (int row = 0; row < Rows; row++)
            {
                var center = new Vector2((column + 0.5f) * step, (row + 0.5f) * step);
                DrawCircle(center, step * 0.40f, dots[column, row] ? OnColor : OffColor, true, -1, true);
                if (dots[column, row])
                {
                    DrawCircle(center, step * 0.2f, new Color("ffd58a"), true, -1, true);
                }
            }
        }
    }

    private void WriteText(bool[,] dots)
    {
        string[][] glyphs = [.. Text.Select(letter => Glyphs.GetValueOrDefault(letter, Glyphs[' ']))];
        int column = (_columns - glyphs.Sum(glyph => glyph[0].Length + 1) + 1) / 2;
        foreach (string[] glyph in glyphs)
        {
            for (int x = 0; x < glyph[0].Length; x++, column++)
            {
                for (int y = 0; y < GlyphHeight && column >= 0 && column < _columns; y++)
                {
                    dots[column, y + 1] = glyph[y][x] == '1';
                }
            }

            column++;
        }
    }
}
