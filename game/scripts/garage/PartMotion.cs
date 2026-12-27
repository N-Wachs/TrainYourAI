using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

public enum PartMotionType
{
    Coming,
    Leaving,

    /// <summary>The cooler lifts off while the CPU below it is changed.</summary>
    MakingRoom,
}

/// <summary>The way of one part into the PC or out of it, with its screws. Only for the eye, the rules are already done.</summary>
public sealed class PartMotion
{
    public const double ComingSeconds = 1.5;
    public const double LeavingSeconds = 1.05;

    private const double MakingRoomSeconds = 2.1;

    // Shares of the way in: approach, wait in front of the place, push in. The rest of the time belongs to the screws.
    private const float ApproachEnd = 0.42f;
    private const float PushStart = 0.52f;
    private const float PushEnd = 0.62f;

    private readonly Node3D _turner;
    private readonly PartMotionType _type;
    private readonly Transform3D _place;
    private readonly Vector3 _away;
    private readonly Vector3 _near;
    private readonly List<Node3D> _screws = [];
    private double _delay;
    private double _time;
    private bool _wasSnapped;
    private bool _wasStarted;

    public PartMotion(PartView view, Node3D turner, PartMotionType type, double delay)
    {
        View = view;
        _turner = turner;
        _type = type;
        _delay = delay;
        _place = view.Transform;
        bool isCase = view.Key == PartKinds.Case;

        // In the coordinates of the PC: the open side is at -X.
        // The power supply has to go straight through the opening in its cover, so it starts completely outside.
        bool isPsu = view.Part.Kind == PartKinds.Psu;
        _near = isCase ? new Vector3(0, 0.12f, 0) : new Vector3(isPsu ? -0.19f : -0.05f, 0, 0);
        _away = isCase ? new Vector3(0, 0.55f, 0.25f) : new Vector3(isPsu ? -0.36f : -0.30f, isPsu ? -0.06f : -0.20f, 0.06f);
        view.Visible = type != PartMotionType.Coming || delay <= 0;
        AddScrews();
        Place(0);
    }

    public PartView View { get; }

    private double Seconds => _type switch
    {
        PartMotionType.Coming => ComingSeconds,
        PartMotionType.Leaving => LeavingSeconds,
        _ => MakingRoomSeconds,
    };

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
            if (_type == PartMotionType.Leaving)
            {
                GarageSounds.Play(_screws.Count > 0 ? "screw" : "part_out", View);
            }
        }

        _time += delta;
        float share = (float)Math.Min(1, _time / Seconds);
        Place(share);
        if (_type == PartMotionType.Coming && !_wasSnapped && share >= PushEnd)
        {
            _wasSnapped = true;
            GarageSounds.Play("part_snap", View);
            if (_screws.Count > 0)
            {
                GarageSounds.Play("screw", View);
            }
        }

        if (share < 1)
        {
            return false;
        }

        Finish();
        return true;
    }

    public void Finish()
    {
        foreach (Node3D screw in _screws)
        {
            screw.QueueFree();
        }

        _screws.Clear();
        if (_type == PartMotionType.Leaving)
        {
            View.QueueFree();
            return;
        }

        View.Visible = true;
        View.Transform = _place;
    }

    private void Place(float share)
    {
        Vector3 offset;
        float turns;
        switch (_type)
        {
            case PartMotionType.Coming:
                float approach = 1 - Mathf.Pow(1 - Mathf.Min(1, share / ApproachEnd), 3);
                float push = Mathf.Pow(Mathf.Clamp((share - PushStart) / (PushEnd - PushStart), 0, 1), 2);
                offset = _away.Lerp(_near, approach) * (1 - push);
                turns = Mathf.Clamp((share - PushEnd) / (1 - PushEnd), 0, 1);
                break;
            case PartMotionType.Leaving:
                turns = 1 - Mathf.Clamp(share / 0.35f, 0, 1);
                offset = _near * Mathf.SmoothStep(0.35f, 0.55f, share);
                offset = offset.Lerp(_away * 1.4f, Mathf.Pow(Mathf.Clamp((share - 0.5f) / 0.5f, 0, 1), 2));
                break;
            default:
                float lift = Mathf.SmoothStep(0f, 0.15f, share) * (1 - Mathf.SmoothStep(0.8f, 1f, share));
                offset = new Vector3(-0.10f, 0.10f, 0) * lift;
                turns = 0;
                break;
        }

        Basis toParent = View.GetParent() is Node3D parent && parent.IsInsideTree() ? parent.GlobalBasis.Inverse() * _turner.GlobalBasis : Basis.Identity;
        View.Transform = _place.Translated(toParent * offset);
        PlaceScrews(turns);
    }

    private void AddScrews()
    {
        Aabb box = View.Box;
        const float inset = 0.008f;
        IEnumerable<Vector3> places = View.Part.Kind switch
        {
            PartKinds.Board => new[] { inset, box.Size.Z - inset }.SelectMany(z => new[] { -inset, -box.Size.Y + inset }
                .Select(y => new Vector3(-0.0018f, y, z))),
            PartKinds.Ssd => [new(box.Position.X, box.Position.Y + inset, box.Position.Z + inset), new(box.Position.X, box.End.Y - inset, box.End.Z - inset)],
            _ => [],
        };

        if (_type == PartMotionType.MakingRoom)
        {
            return;
        }

        foreach (Vector3 place in places)
        {
            Node3D screw = CreateScrew();
            screw.Position = place;
            screw.SetMeta("place", place);
            View.AddChild(screw);
            _screws.Add(screw);
        }
    }

    private void PlaceScrews(float turns)
    {
        for (int index = 0; index < _screws.Count; index++)
        {
            // One after the other.
            float own = Mathf.Clamp(turns * 1.6f - index * 0.2f, 0, 1);
            Node3D screw = _screws[index];
            screw.Visible = turns > 0 && own > 0;
            screw.Position = screw.GetMeta("place").AsVector3() + new Vector3(-0.03f * (1 - own), 0, 0);
            screw.Rotation = new Vector3(own * -Mathf.Tau * 4, 0, 0);
        }
    }

    private static Node3D CreateScrew()
    {
        var root = new Node3D();
        var steel = new StandardMaterial3D { AlbedoColor = new Color("c9ccd2"), Metallic = 1, Roughness = 0.35f };
        var dark = new StandardMaterial3D { AlbedoColor = new Color("2a2c30"), Roughness = 0.6f };
        root.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.0034f, BottomRadius = 0.0034f, Height = 0.002f, RadialSegments = 20, Rings = 1, Material = steel },
            Rotation = new Vector3(0, 0, Mathf.Pi / 2),
        });
        root.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.0016f, BottomRadius = 0.0016f, Height = 0.008f, RadialSegments = 12, Rings = 1, Material = steel },
            Rotation = new Vector3(0, 0, Mathf.Pi / 2),
            Position = new Vector3(0.004f, 0, 0),
        });
        foreach (Vector3 size in new Vector3[] { new(0.0005f, 0.0042f, 0.0008f), new(0.0005f, 0.0008f, 0.0042f) })
        {
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = dark }, Position = new Vector3(-0.001f, 0, 0) });
        }

        return root;
    }
}
