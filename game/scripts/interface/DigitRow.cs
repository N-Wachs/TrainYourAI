using System.Globalization;
using Godot;

namespace TrainYourAI.Game;

/// <summary>The size of a model in large digits. Places that are not used are shown as dark zeros.</summary>
public partial class DigitRow : Control
{
    private const int LeastDigits = 12;

    private string _digits = "";

    public int FontSize { get; init; } = 108;

    public DigitRow()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowNumber(double number)
    {
        string digits = Math.Floor(number + 1e-6).ToString("F0", CultureInfo.InvariantCulture);
        if (digits != _digits)
        {
            _digits = digits;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        int count = Math.Max(LeastDigits, (_digits.Length + 2) / 3 * 3);
        const float commaShare = 0.3f;
        float cell = Size.X / (count + (count / 3 - 1) * commaShare);
        int size = Mathf.Min(FontSize, Mathf.FloorToInt(cell * 1.42f));
        Font font = UiStyle.DisplayFont;
        float baseline = (Size.Y - font.GetHeight(size)) / 2 + font.GetAscent(size);
        float x = 0;
        for (int index = 0; index < count; index++)
        {
            int place = index - (count - _digits.Length);
            bool isUsed = place >= 0 && _digits != "0";
            DrawCentered(font, isUsed ? _digits[place].ToString() : "0", x, cell, baseline, size, isUsed);
            x += cell;
            if ((count - 1 - index) % 3 == 0 && index < count - 1)
            {
                DrawCentered(font, ",", x, cell * commaShare, baseline, size, isUsed);
                x += cell * commaShare;
            }
        }
    }

    private void DrawCentered(Font font, string text, float x, float width, float baseline, int size, bool isUsed)
    {
        float textWidth = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        DrawString(font, new Vector2(x + (width - textWidth) / 2, baseline), text, HorizontalAlignment.Left, -1, size, isUsed ? UiStyle.Text : UiStyle.Line);
    }
}
