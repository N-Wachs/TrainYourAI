using Godot;

namespace TrainYourAI.Game;

/// <summary>Shows above the size slider how far the VRAM is enough and where the slow RAM begins.</summary>
public partial class MemoryZones : Control
{
    private const int TextSize = 16;
    private const float Space = 4;

    private float _border = 1;
    private float _knobSize;
    private string _vram = "";
    private string _ram = "";
    private string? _note;

    public MemoryZones()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <param name="border">Place on the slider, 1 if the RAM is not needed.</param>
    public void ShowBorder(double border, float knobSize, string vram, string ram)
    {
        if (_note != null || Mathf.Abs(_border - (float)border) > 0.0005f || _knobSize != knobSize || _vram != vram || _ram != ram)
        {
            _note = null;
            _border = (float)border;
            _knobSize = knobSize;
            _vram = vram;
            _ram = ram;
            QueueRedraw();
        }
    }

    /// <summary>Only a text, while there is no memory.</summary>
    public void ShowNote(string note)
    {
        if (_note != note)
        {
            _note = note;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_note != null)
        {
            DrawString(UiStyle.GetFont(400), new Vector2(0, 18), _note, HorizontalAlignment.Left, -1, TextSize, UiStyle.SoftText);
            DrawRect(new Rect2(0, Size.Y - 3, Size.X, 3), UiStyle.Line);
            return;
        }

        bool hasRam = _border < 0.999f;
        float end = hasRam ? _knobSize / 2 + (Size.X - _knobSize) * _border : Size.X;
        DrawZone("VRAM", _vram, 0, end - (hasRam ? Space / 2 : 0), UiStyle.Accent, UiStyle.SoftText);
        if (hasRam)
        {
            DrawZone("+ RAM", _ram, end + Space / 2, Size.X, UiStyle.Gold, UiStyle.Gold);
        }
    }

    private void DrawZone(string name, string size, float from, float to, Color line, Color color)
    {
        Font font = UiStyle.GetFont(400);
        foreach (string text in new[] { $"{name} {size}", name })
        {
            if (to - from > font.GetStringSize(text, HorizontalAlignment.Left, -1, TextSize).X)
            {
                DrawString(font, new Vector2(from, 18), text, HorizontalAlignment.Left, -1, TextSize, color);
                break;
            }
        }

        DrawRect(new Rect2(from, Size.Y - 3, Mathf.Max(2, to - from), 3), line);
    }
}
