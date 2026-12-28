using Godot;

namespace TrainYourAI.Game.Garage;

public enum PartMotionType
{
    Coming,
    Leaving,

    /// <summary>The cooler lifts off while the CPU below it is changed.</summary>
    MakingRoom,
}

/// <summary>The way of one part into a machine or out of it. Only for the eye, the rules are already done.</summary>
public abstract class ViewMotion
{
    private double _delay;
    private double _time;
    private bool _wasStarted;

    protected ViewMotion(PartView view, PartMotionType type, double delay)
    {
        View = view;
        Type = type;
        Target = view.Transform;
        _delay = delay;
        view.Visible = type != PartMotionType.Coming || delay <= 0;
    }

    public PartView View { get; }

    public bool IsLeaving => Type == PartMotionType.Leaving;

    protected PartMotionType Type { get; }

    /// <summary>Where the part belongs.</summary>
    protected Transform3D Target { get; }

    protected abstract double Seconds { get; }

    /// <summary>True when it is finished.</summary>
    public bool Step(double delta)
    {
        if (_delay > 0)
        {
            _delay -= delta;
            return false;
        }

        if (!_wasStarted)
        {
            _wasStarted = true;
            View.Visible = true;
            Begin();
        }

        _time += delta;
        float share = (float)Math.Min(1, _time / Seconds);
        Place(share);
        if (share < 1)
        {
            return false;
        }

        Finish();
        return true;
    }

    /// <summary>Everything is at once as it should be at the end.</summary>
    public virtual void Finish()
    {
        if (IsLeaving)
        {
            View.QueueFree();
            return;
        }

        View.Visible = true;
        View.Transform = Target;
    }

    /// <summary>The first sound.</summary>
    protected virtual void Begin()
    {
    }

    /// <param name="share">0 to 1, how much of the time is over.</param>
    protected abstract void Place(float share);
}
