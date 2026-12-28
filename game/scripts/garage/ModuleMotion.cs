using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>A module of a server: it comes to the front of its bay, is pushed in on its rails and snaps in, or the other way round.</summary>
public sealed class ModuleMotion : ViewMotion
{
    public const double LeavingSeconds = 1.3;

    private const double ComingSeconds = 1.7;

    // Shares of the way in: approach, wait in front of the bay, push in.
    private const float ApproachEnd = 0.32f;
    private const float PushStart = 0.38f;
    private const float PushEnd = 0.94f;
    private const float PullEnd = 0.58f;

    /// <summary>In front of the bay, just outside of the rack.</summary>
    private static readonly Vector3 Near = new(0, 0, 0.74f);

    /// <summary>Between the rack and the player.</summary>
    private static readonly Vector3 Away = new(0, -0.35f, 1.25f);

    private bool _wasPushed;
    private bool _wasSnapped;

    public ModuleMotion(PartView view, PartMotionType type, double delay) : base(view, type, delay)
    {
        Place(0);
    }

    protected override double Seconds => IsLeaving ? LeavingSeconds : ComingSeconds;

    protected override void Begin()
    {
        if (IsLeaving)
        {
            GarageSounds.Play("part_out", View);
            GarageSounds.Play("package_slide", View, 1.25f, -4);
        }
    }

    protected override void Place(float share)
    {
        Vector3 offset;
        float size;
        if (IsLeaving)
        {
            float pulled = Mathf.SmoothStep(0f, PullEnd, share);
            float gone = Mathf.Pow(Mathf.Clamp((share - PullEnd) / (1 - PullEnd), 0, 1), 2);
            offset = (Near * pulled).Lerp(Away, gone);
            size = 1 - 0.9f * gone;
        }
        else
        {
            PlaySounds(share);
            float approach = 1 - Mathf.Pow(1 - Mathf.Min(1, share / ApproachEnd), 3);
            // Slowly onto the rails, then with a push to the end.
            float push = Mathf.Pow(Mathf.Clamp((share - PushStart) / (PushEnd - PushStart), 0, 1), 1.7f);
            offset = Away.Lerp(Near, approach) * (1 - push);
            size = 0.1f + 0.9f * approach;
        }

        View.Transform = new Transform3D(Target.Basis.Scaled(Vector3.One * size), Target.Origin + Target.Basis * offset);
    }

    private void PlaySounds(float share)
    {
        if (!_wasPushed && share >= PushStart)
        {
            _wasPushed = true;
            GarageSounds.Play("package_slide", View, 1.15f, -4);
        }

        if (!_wasSnapped && share >= PushEnd)
        {
            _wasSnapped = true;
            GarageSounds.Play("part_snap", View, 0.8f);
        }
    }
}
