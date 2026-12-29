using Godot;

namespace TrainYourAI.Game;

/// <summary>The flame of the streak. It burns bigger and in other colours the longer the streak is.</summary>
public partial class StreakFlame : Control
{
    private const int PointsPerSide = 14;

    private static readonly int[] Steps = [3, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50];

    // Outer, middle and inner colour, one row for each step.
    private static readonly Color[][] FlameColors =
    [
        [new("ff8a3c"), new("ffb347"), new("ffe08a")],
        [new("ff7a2e"), new("ffab3d"), new("ffe58f")],
        [new("ff642b"), new("ff9f33"), new("ffeb9c")],
        [new("ff4b33"), new("ff8a2b"), new("fff0a6")],
        [new("e93d8c"), new("ff7a45"), new("fff2b0")],
        [new("b144f0"), new("d46bff"), new("f5e4ff")],
        [new("6a5cff"), new("4fb3ff"), new("e2f6ff")],
        [new("2f8cff"), new("4cd4ff"), new("e0f8ff")],
        [new("12b3e8"), new("48e6f5"), new("dcffff")],
        [new("0ec4b6"), new("48ecd4"), new("ddfff8")],
        [new("18cc7e"), new("5ef2a5"), new("e2ffef")],
        [new("32d94e"), new("82f774"), new("ecffe5")],
    ];

    private readonly List<(Vector2 Position, Vector2 Speed, double Age, double Life, float Size)> _sparks = [];
    private readonly Vector2[] _shape = new Vector2[PointsPerSide * 2 - 2];
    private int _streak;
    private double _time;
    private float _strength;
    private float _pop;
    private double _sparkPause;

    public float NumberAlpha { get; set; } = 1;

    public void ShowAtOnce(int streak)
    {
        _streak = streak;
        _strength = streak > 0 ? 1 : 0;
    }

    /// <summary>Returns true if the streak has just reached the next step.</summary>
    public bool ShowStreak(int streak)
    {
        if (streak == _streak)
        {
            return false;
        }

        bool isStep = streak > _streak && Steps.Contains(streak);
        if (streak > _streak)
        {
            _pop = isStep ? 1 : 0.45f;
            AddSparks(isStep ? 26 : 5);
        }

        _streak = streak;
        return isStep;
    }

    public override void _Process(double delta)
    {
        float seconds = (float)delta;
        float progress = (float)GetLevel() / Steps.Length;
        _time += delta * (1 + 0.75 * progress);
        _strength = Mathf.MoveToward(_strength, _streak > 0 ? 1 : 0, seconds * 4);
        _pop = Mathf.MoveToward(_pop, 0, seconds * 2.2f);
        _sparkPause -= delta;
        if (_streak >= Steps[1] && _sparkPause <= 0)
        {
            _sparkPause = 0.7 / (1 + progress * 5);
            AddSparks(1);
        }

        for (int index = _sparks.Count - 1; index >= 0; index--)
        {
            var spark = _sparks[index];
            spark.Age += delta;
            spark.Position += spark.Speed * seconds;
            spark.Speed += new Vector2(0, -30) * seconds;
            if (spark.Age >= spark.Life)
            {
                _sparks.RemoveAt(index);
            }
            else
            {
                _sparks[index] = spark;
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        int level = GetLevel();
        float progress = (float)level / Steps.Length;
        float height = (50 + progress * 32) * (1 + 0.28f * _pop);
        var foot = new Vector2(48, Size.Y - 8);
        Color[] colors = FlameColors[level];
        if (_strength > 0.01f)
        {
            DrawGlow(foot + new Vector2(0, -height * 0.4f), height * (0.85f + 0.5f * _pop), colors[0]);
        }

        // Without a streak a grey flame waits.
        DrawLayer(foot, height, 1, GetColor(colors[0], UiStyle.Raised), 0);
        DrawLayer(foot + new Vector2(0, -2), height * 0.68f, 0.72f, GetColor(colors[1], UiStyle.Line), 1.7f);
        DrawLayer(foot + new Vector2(0, -4), height * 0.4f, 0.46f, GetColor(colors[2], UiStyle.RaisedHover), 3.1f);

        foreach (var spark in _sparks)
        {
            float left = 1 - (float)(spark.Age / spark.Life);
            DrawCircle(spark.Position, spark.Size * left, new Color(colors[1], left), true, -1, true);
        }

        if (NumberAlpha > 0.01f)
        {
            Font font = UiStyle.DisplayFont;
            int size = 40 + (int)(10 * _pop);
            string text = _streak.ToString();
            float textWidth = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
            float baseline = 52 + size * 0.36f;
            Color color = UiStyle.SoftText.Lerp(colors[1], _strength);
            DrawString(font, new Vector2(122 - textWidth / 2, baseline), text, HorizontalAlignment.Left, -1, size, new Color(color, color.A * NumberAlpha));
        }
    }

    private int GetLevel() => Steps.Count(step => _streak >= step);

    private Color GetColor(Color burning, Color cold) => cold.Lerp(burning, _strength);

    private void DrawGlow(Vector2 center, float radius, Color color)
    {
        const int rings = 9;
        for (int ring = rings; ring > 0; ring--)
        {
            DrawCircle(center, radius * ring / rings, new Color(color, 0.018f * _strength), true, -1, true);
        }
    }

    /// <summary>A drop with a waving tip.</summary>
    private void DrawLayer(Vector2 foot, float height, float width, Color color, float phase)
    {
        float halfWidth = height * 0.4f * Mathf.Lerp(width, 1, 0.55f);
        float motion = _strength;
        for (int index = 0; index < PointsPerSide; index++)
        {
            float share = (float)index / (PointsPerSide - 1);
            // Round at the bottom, thin at the top.
            float half = halfWidth * Mathf.Sqrt(Mathf.Sin(Mathf.Pi * Mathf.Pow(share, 0.62f)) + 0.0001f) * Mathf.Pow(1 - share, 0.42f) * 1.28f;
            float sway = Mathf.Sin((float)_time * 5.2f + phase + share * 3.4f) * height * 0.075f * share * share * 1.6f * motion
                + Mathf.Sin((float)_time * 8.7f + phase * 2 + share * 6) * height * 0.025f * share * motion;
            float lift = 1 + 0.05f * Mathf.Sin((float)_time * 6.1f + phase) * motion;
            float y = foot.Y - height * lift * share;
            _shape[index] = new Vector2(foot.X + sway + half, y);
            if (index > 0 && index < PointsPerSide - 1)
            {
                _shape[_shape.Length - index] = new Vector2(foot.X + sway - half, y);
            }
        }

        DrawColoredPolygon(_shape, color);
        DrawPolyline([.. _shape, _shape[0]], color, 2, true);
    }

    private void AddSparks(int count)
    {
        for (int index = 0; index < count; index++)
        {
            float angle = (float)GD.RandRange(-Mathf.Pi * 0.95, -Mathf.Pi * 0.05);
            float speed = (float)GD.RandRange(20, count > 5 ? 95 : 45);
            _sparks.Add((new Vector2(48 + (float)GD.RandRange(-14, 14), Size.Y - 30), new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed),
                0, GD.RandRange(0.5, 1.1), (float)GD.RandRange(2, 4)));
        }
    }
}
