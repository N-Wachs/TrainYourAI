using Godot;

namespace TrainYourAI.Game;

/// <summary>Draws the background of the tokens of a text, in the colours of the tokenizer page.</summary>
public sealed class TokenPainter
{
    private const float Strength = 0.42f;

    private readonly IReadOnlyList<string> _tokens;
    private readonly Func<int, Rect2> _getLetterBox;
    private readonly int[] _ends;
    private List<(Rect2 Box, Color Color, int Token)>? _boxes;

    /// <param name="getLetterBox">Where a letter of the complete text lies.</param>
    public TokenPainter(IReadOnlyList<string> tokens, Func<int, Rect2> getLetterBox)
    {
        _tokens = tokens;
        _getLetterBox = getLetterBox;
        _ends = new int[tokens.Count];
        int end = 0;
        for (int index = 0; index < tokens.Count; index++)
        {
            _ends[index] = end += tokens[index].Length;
        }
    }

    /// <summary>How many letters of the text belong to the first tokens.</summary>
    public int CountLetters(int tokens) => tokens <= 0 || _ends.Length == 0 ? 0 : _ends[Math.Min(tokens, _ends.Length) - 1];

    public void Draw(CanvasItem canvas, int tokens)
    {
        // The complete text is already arranged while it is written, so the places never change.
        _boxes ??= FindBoxes();
        foreach ((Rect2 box, Color color, int token) in _boxes)
        {
            if (token < tokens)
            {
                canvas.DrawStyleBox(UiStyle.GetBox(color, 5), box);
            }
        }
    }

    private List<(Rect2 Box, Color Color, int Token)> FindBoxes()
    {
        var boxes = new List<(Rect2, Color, int)>();
        for (int index = 0; index < _tokens.Count; index++)
        {
            string token = _tokens[index].Trim();
            Color color = token.Length > 1 ? new Color(UiStyle.GetTokenColor(token), Strength) : new Color(UiStyle.Text, 0.08f);
            Rect2? line = null;
            for (int letter = _ends[index] - _tokens[index].Length; letter < _ends[index]; letter++)
            {
                char character = _tokens[index][letter - _ends[index] + _tokens[index].Length];
                Rect2 box = _getLetterBox(letter);
                if (char.IsWhiteSpace(character) || box.Size.X <= 0)
                {
                    continue;
                }

                if (line is { } open && Mathf.Abs(open.Position.Y - box.Position.Y) > 2)
                {
                    boxes.Add((Shrink(open), color, index));
                    line = null;
                }

                line = line?.Merge(box) ?? box;
            }

            if (line is { } last)
            {
                boxes.Add((Shrink(last), color, index));
            }
        }

        return boxes;
    }

    private static Rect2 Shrink(Rect2 box) => new(box.Position.X + 0.5f, box.Position.Y + 1, Math.Max(2, box.Size.X - 1), box.Size.Y - 2);
}
