using Godot;
using TrainYourAI.Game.Garage;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Game.Online;

/// <summary>Another player in the garage: a capsule in the colour of the player with two eyes that show where it looks.</summary>
public partial class Bean : Node3D
{
    private const float Height = 1.5f;
    private const float Radius = 0.27f;
    private const float EyeHeight = 1.19f;
    private const float StepLength = 0.75f;

    /// <summary>A bit longer than the time between two messages, so there is never a stop in between.</summary>
    private const double MoveSeconds = 0.1;
    private const float JumpDistance = 2.5f;
    private const float FadeStart = 1.1f;
    private const float FadeEnd = 0.5f;
    private const float MostTransparent = 0.88f;

    private readonly List<GeometryInstance3D> _shapes = [];
    private readonly Node3D _head = new() { Position = new Vector3(0, EyeHeight, 0) };
    private Vector3 _from;
    private Vector3 _to;
    private float _fromYaw;
    private float _toYaw;
    private float _fromPitch;
    private float _toPitch;
    private double _time = 1;
    private bool _wasPlaced;
    private float _walked;

    public Bean(OnlinePlayer player)
    {
        Player = player;
    }

    public Bean() : this(new OnlinePlayer(1, "", PlayerColor.Blue))
    {
    }

    public OnlinePlayer Player { get; }

    public Presence? Presence { get; private set; }

    /// <summary>Where the name belongs.</summary>
    public Vector3 Top => GlobalPosition + Vector3.Up * (Height + 0.08f);

    /// <summary>In front of the body, where the player carries the package.</summary>
    public Transform3D Hands => new(GlobalBasis, GlobalPosition + GlobalBasis * new Vector3(0, 0.66f, -Radius - 0.2f));

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        var skin = new StandardMaterial3D { AlbedoColor = OnlineParts.GetColor(Player.Color), Roughness = 0.45f };
        Add(this, new CapsuleMesh { Radius = Radius, Height = Height }, skin, new Vector3(0, Height / 2, 0), Vector3.One);
        AddChild(_head);
        var white = new StandardMaterial3D { AlbedoColor = new Color("f4f4f2"), Roughness = 0.25f };
        var black = new StandardMaterial3D { AlbedoColor = new Color("14171d"), Roughness = 0.2f };
        foreach (int side in new[] { -1, 1 })
        {
            var eye = new SphereMesh { Radius = 0.06f, Height = 0.12f };
            Add(_head, eye, white, new Vector3(side * 0.09f, 0, -Radius + 0.035f), new Vector3(1, 1.5f, 0.6f));
            Add(_head, eye, black, new Vector3(side * 0.09f, 0, -Radius + 0.012f), new Vector3(0.55f, 0.9f, 0.4f));
        }
    }

    public void Show(Presence presence)
    {
        if (ReferenceEquals(presence, Presence))
        {
            return;
        }

        Presence = presence;
        _from = Position;
        _fromYaw = Rotation.Y;
        _fromPitch = _head.Rotation.X;
        _to = new Vector3(presence.X, presence.Y, presence.Z);
        _toYaw = presence.Yaw;
        _toPitch = presence.Pitch * 0.35f;
        _time = 0;
        if (!_wasPlaced || _from.DistanceTo(_to) > JumpDistance)
        {
            _wasPlaced = true;
            _time = MoveSeconds;
            _from = _to;
        }
    }

    /// <param name="camera">What is too close to it becomes transparent.</param>
    /// <param name="workplace">While the player sits or works, nobody may stand in the way to this point.</param>
    public void Step(double delta, Camera3D camera, Vector3? workplace)
    {
        _time = Math.Min(MoveSeconds, _time + delta);
        float share = (float)(_time / MoveSeconds);
        Vector3 before = Position;
        Position = _from.Lerp(_to, share);
        Rotation = new Vector3(0, Mathf.LerpAngle(_fromYaw, _toYaw, share), 0);
        _head.Rotation = new Vector3(Mathf.Lerp(_fromPitch, _toPitch, share), 0, 0);
        StepSound(before);
        Fade(camera.GlobalPosition, workplace);
    }

    private void StepSound(Vector3 before)
    {
        float moved = new Vector2(Position.X - before.X, Position.Z - before.Z).Length();
        if (moved > 1)
        {
            return;
        }

        _walked += moved;
        if (_walked > StepLength)
        {
            _walked = 0;
            GarageSounds.Play($"footstep_{GD.RandRange(1, 5)}", this, 1, -4);
        }
    }

    private void Fade(Vector3 camera, Vector3? workplace)
    {
        Vector3 nearest = GlobalPosition with { Y = Mathf.Clamp(camera.Y, GlobalPosition.Y, GlobalPosition.Y + Height) };
        float distance = nearest.DistanceTo(camera);
        if (workplace is { } place)
        {
            var body = new Vector2(GlobalPosition.X, GlobalPosition.Z);
            Vector2 onWay = Geometry2D.GetClosestPointToSegment(body, new Vector2(camera.X, camera.Z), new Vector2(place.X, place.Z));
            Visible = onWay.DistanceTo(body) > Radius + 0.3f;
        }
        else
        {
            Visible = true;
        }

        float transparency = Mathf.Clamp((FadeStart - distance) / (FadeStart - FadeEnd), 0, 1) * MostTransparent;
        foreach (GeometryInstance3D shape in _shapes)
        {
            shape.Transparency = transparency;
        }
    }

    private void Add(Node3D parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
    {
        var shape = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = position, Scale = scale };
        parent.AddChild(shape);
        _shapes.Add(shape);
    }
}
