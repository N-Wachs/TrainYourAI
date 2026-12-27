using Godot;

namespace TrainYourAI.Game;

/// <summary>Five small dots: how many ratings of the current focus are done.</summary>
public partial class RatingDots : Control
{
    private const float Radius = 7;
    private const float Step = 24;

    private int _done;
    private bool _isActive;
    private double _pop = 1;

    public RatingDots()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Show(int done, bool isActive)
    {
        if (done == _done && isActive == _isActive)
        {
            return;
        }

        _pop = done > _done ? 0 : 1;
        _done = done;
        _isActive = isActive;
        SetProcess(true);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _pop = Math.Min(1, _pop + delta * 4);
        QueueRedraw();
        if (_pop >= 1)
        {
            SetProcess(false);
        }
    }

    public override void _Draw()
    {
        for (int index = 0; _isActive && index < TrainYourAI.Simulation.Game.RatingsPerFocus; index++)
        {
            float radius = Radius + (index == _done - 1 ? 5 * Mathf.Sin((float)_pop * Mathf.Pi) : 0);
            var center = new Vector2(Radius + index * Step, Size.Y / 2);
            DrawCircle(center, radius, index < _done ? UiStyle.Accent : UiStyle.Raised, true, -1, true);
            if (index == _done)
            {
                DrawCircle(center, radius - 1, UiStyle.Accent, false, 2, true);
            }
        }
    }
}
