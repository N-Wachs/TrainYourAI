using Godot;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Game;

/// <summary>The AI Index of all tests of a training over the number of ratings.</summary>
public partial class IndexCurve : Control
{
    private const float Bottom = 22;
    private const float Left = 34;

    private readonly TrainingRun _run;
    private int _count = -1;
    private int _ratings = -1;

    public IndexCurve(TrainingRun run)
    {
        _run = run;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Refresh()
    {
        if (_count != _run.TestHistory.Count || _ratings != _run.RatingCount)
        {
            _count = _run.TestHistory.Count;
            _ratings = _run.RatingCount;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Font font = UiStyle.GetFont(400);
        float height = Size.Y - Bottom;
        List<TestResult> tests = _run.TestHistory;
        double highest = tests.Select(test => test.Index).DefaultIfEmpty(0).Max();
        double lowest = tests.Select(test => test.Index).DefaultIfEmpty(0).Min();
        double range = Math.Max(2, (highest - lowest) * 1.3);
        double from = Math.Max(0, (highest + lowest - range) / 2);
        for (int line = 0; line < 4; line++)
        {
            float y = Mathf.Round(6 + (height - 12) * line / 3) + 0.5f;
            DrawLine(new Vector2(Left, y), new Vector2(Size.X, y), UiStyle.Line, 1);
            if (tests.Count > 0)
            {
                string value = Ui.Number(from + range * (3 - line) / 3);
                float width = font.GetStringSize(value, HorizontalAlignment.Left, -1, 13).X;
                DrawString(font, new Vector2(Left - 7 - width, y + 5), value, HorizontalAlignment.Left, -1, 13, UiStyle.SoftText);
            }
        }

        string ratings = $"{_run.RatingCount} rating{(_run.RatingCount == 1 ? "" : "s")}";
        DrawString(font, new Vector2(Size.X - font.GetStringSize(ratings, HorizontalAlignment.Left, -1, 15).X, Size.Y - 3), ratings, HorizontalAlignment.Left, -1, 15, UiStyle.SoftText);
        if (tests.Count == 0)
        {
            DrawString(font, new Vector2(Left, Size.Y - 3), "Every test adds a point here", HorizontalAlignment.Left, -1, 15, UiStyle.SoftText);
            return;
        }

        double last = Math.Max(5, _run.RatingCount);
        Vector2[] points = [.. tests.Select(test => new Vector2(
            Left + 8 + (Size.X - Left - 18) * (float)(test.RatingCount / last),
            6 + (height - 12) * (float)(1 - (test.Index - from) / range)))];
        if (points.Length > 1)
        {
            DrawPolyline(points, UiStyle.Accent, 3.5f, true);
        }

        foreach (Vector2 point in points)
        {
            DrawCircle(point, point == points[^1] ? 6.5f : 4, point == points[^1] ? UiStyle.Gold : UiStyle.Accent, true, -1, true);
        }
    }
}
