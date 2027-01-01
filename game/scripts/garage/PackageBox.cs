using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// The delivery. It slides through the hatch, can be carried, put down and unpacked everywhere.
/// The box itself holds nothing, the parts are in the state of the simulation.
/// </summary>
public partial class PackageBox : StaticBody3D, IUsable
{
    private enum BoxState
    {
        Hidden,
        Arriving,
        Lying,
        Carried,
        CarriedByOther,
        Opening,
    }

    private const double KnockSeconds = 0.9;
    private const double ArriveSeconds = 2.0;
    private const double OpenSeconds = 1.5;

    /// <summary>So long the host may take to answer before the package is shown again.</summary>
    private const double AnswerSeconds = 2;
    private const float PutDownDistance = 0.62f;

    private static readonly Vector3 BoxSize = new(0.45f, 0.25f, 0.35f);

    private readonly Simulation.Game _game;
    private readonly Player _player;
    private Node3D _closed = null!;
    private Node3D _opened = null!;
    private CollisionShape3D _shape = null!;
    private BoxState _state = BoxState.Hidden;
    private double _time;
    private bool _wasSliding;
    private bool _wasLanded;
    private bool _wasOpened;
    private bool _wasClosed;
    private Vector3 _dropFrom;
    private double _dropTime = 1;

    /// <summary>Where the hands of the other player are who carries it.</summary>
    private Func<Transform3D?>? _hands;

    public PackageBox(Simulation.Game game, Player player)
    {
        _game = game;
        _player = player;
    }

    public PackageBox() : this(null!, null!)
    {
    }

    /// <summary>The parts go to the inventory. With the machine at which it happens, or null.</summary>
    public event Action<MachineView?>? Unpacked;

    /// <summary>In a lobby the host has to agree, until then the package is already shown in the hands.</summary>
    public event Action? TakeWanted;

    /// <summary>It lies here now.</summary>
    public event Action<Transform3D>? WasPutDown;

    /// <summary>0 closed, 1 open: the flap in the garage door.</summary>
    public event Action<float>? HatchMoved;

    /// <summary>What the player looks at while carrying the package.</summary>
    public IUsable? AimedAt { get; set; }

    public bool IsCarried => _state == BoxState.Carried;

    public OutlineTarget Outline => new(_closed);

    public bool IsLying => _state == BoxState.Lying;

    public string? UseHint => _state switch
    {
        BoxState.Lying => "Pick up the package",
        BoxState.Carried when MachineView.Find(AimedAt) is { } view => view.Pc.IsOn ? $"Unpack and open {view.Title}, switches it off" : $"Unpack and open {view.Title}",
        BoxState.Carried => "Unpack here",
        _ => null,
    };

    public string? SecondHint => _state switch
    {
        BoxState.Lying => "Unpack here",
        BoxState.Carried => "Put down",
        _ => null,
    };

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        CollisionMask = 0;
        CollisionLayer = 0;
        _shape = new CollisionShape3D { Shape = new BoxShape3D { Size = BoxSize }, Position = Vector3.Up * BoxSize.Y / 2 };
        AddChild(_shape);
        _closed = PartModels.CreateExtra("package_closed") ?? CreateStandIn();
        _opened = PartModels.CreateExtra("package_open") ?? CreateStandIn();
        AddChild(_closed);
        AddChild(_opened);
        PlaceInRoom();
    }

    /// <summary>After loading or moving the package already lies at the hatch, wherever it was before.</summary>
    public void PlaceInRoom()
    {
        if (IsCarried)
        {
            _player.Carried = null;
            AimedAt = null;
        }

        HatchMoved?.Invoke(0);
        _dropTime = 1;
        _closed.Position = _opened.Position = Vector3.Zero;
        Transform = GetLyingTransform();
        SetState(_game.State.Package.Count > 0 ? BoxState.Lying : BoxState.Hidden);
    }

    /// <summary>For a lobby: what the host says about the only package.</summary>
    /// <param name="place">Null if it lies at the garage door.</param>
    /// <param name="hands">Null if nobody else carries it.</param>
    /// <returns>True if somebody else took it out of the hands of this player.</returns>
    public bool Follow(Transform3D? place, bool isMine, Func<Transform3D?>? hands)
    {
        _hands = hands;

        // If it lies for the host but is carried here, the host does not know it yet.
        if (isMine || _game.State.Package.Count == 0 || (IsCarried && hands == null) || _state == BoxState.Opening)
        {
            return false;
        }

        if (hands != null)
        {
            bool wasCarried = IsCarried;
            LeaveHands();
            HatchMoved?.Invoke(0);
            _dropTime = 1;
            _closed.Position = _opened.Position = Vector3.Zero;
            SetState(BoxState.CarriedByOther);
            return wasCarried;
        }

        if (place is { } wanted)
        {
            if (_state == BoxState.CarriedByOther)
            {
                _dropFrom = GlobalPosition;
                _dropTime = 0;
            }

            if (_state != BoxState.Lying || GlobalPosition.DistanceTo(wanted.Origin) > 0.05f)
            {
                SetState(BoxState.Lying);
                GlobalTransform = wanted;
                CollisionLayer = new Vector2(wanted.Origin.X - _player.GlobalPosition.X, wanted.Origin.Z - _player.GlobalPosition.Z).Length() < 0.7f ? Layers.Usable : Layers.Solid;
            }
        }
        else if (_state == BoxState.CarriedByOther || (_state == BoxState.Lying && GlobalPosition.DistanceTo(GetLyingTransform().Origin) > 0.05f))
        {
            PlaceInRoom();
        }

        return false;
    }

    /// <summary>A new delivery. If a package is still there, the parts are simply in the same one.</summary>
    public void Arrive()
    {
        Sound.Instance?.PlayAt("knock", GaragePlaces.Hatch);
        if (_state is BoxState.Hidden or BoxState.Opening)
        {
            SetState(BoxState.Arriving);
            Position = GaragePlaces.Hatch;
        }
    }

    public void Use()
    {
        if (_state == BoxState.Lying)
        {
            SetState(BoxState.Carried);
            _player.Carried = this;
            GarageSounds.Play("part_pick", this);
            TakeWanted?.Invoke();
        }
        else if (_state == BoxState.Carried)
        {
            MachineView? view = MachineView.Find(AimedAt);
            PutDown();
            Open(view);
        }
    }

    public void UseSecond()
    {
        if (_state == BoxState.Lying)
        {
            Open(null);
        }
        else if (_state == BoxState.Carried)
        {
            PutDown();
        }
    }

    public override void _Process(double delta)
    {
        _time += delta;
        FollowState();
        switch (_state)
        {
            case BoxState.Arriving:
                StepArriving();
                break;
            case BoxState.Carried:
                Follow((float)delta);
                break;
            case BoxState.CarriedByOther when _hands?.Invoke() is { } hands:
                GlobalTransform = hands;
                break;
            case BoxState.Lying or BoxState.Opening:
                StepDrop(delta);
                break;
        }

        if (_state == BoxState.Opening && _time > OpenSeconds)
        {
            float rest = 1 - (float)((_time - OpenSeconds) / 0.25);
            _opened.Scale = Vector3.One * Mathf.Max(rest, 0.01f);
            if (rest <= 0)
            {
                SetState(BoxState.Hidden);
            }
        }
    }

    /// <summary>In a lobby somebody else can unpack it, also while it is carried here.</summary>
    private void FollowState()
    {
        bool isEmpty = _game.State.Package.Count == 0;
        if (isEmpty && _state is (BoxState.Lying or BoxState.Carried or BoxState.CarriedByOther))
        {
            LeaveHands();
            SetState(BoxState.Hidden);
        }
        else if (!isEmpty && _game.IsCopy && _state == BoxState.Hidden && _time > AnswerSeconds)
        {
            // The host did not unpack it after all.
            PlaceInRoom();
        }
    }

    private void LeaveHands()
    {
        if (IsCarried)
        {
            _player.Carried = null;
            AimedAt = null;
        }
    }

    private void SetState(BoxState state)
    {
        _state = state;
        _time = 0;
        _wasSliding = _wasLanded = _wasOpened = _wasClosed = false;
        _closed.Visible = state is BoxState.Lying or BoxState.Carried or BoxState.CarriedByOther;
        _opened.Visible = state == BoxState.Opening;
        _opened.Scale = Vector3.One;
        CollisionLayer = state == BoxState.Lying ? Layers.Solid : 0;
    }

    private static Transform3D GetLyingTransform() => new(Basis.FromEuler(new Vector3(0, 0.12f, 0)), GaragePlaces.Package);

    private void StepArriving()
    {
        double time = _time - KnockSeconds;
        float flap = Mathf.SmoothStep(0f, 0.35f, (float)time) * (1 - Mathf.SmoothStep(1.0f, 1.45f, (float)time));
        HatchMoved?.Invoke(flap);
        if (time > 0 && !_wasOpened)
        {
            _wasOpened = true;
            GarageSounds.Play("hatch_open", this);
        }
        else if (time > 1.05 && !_wasClosed)
        {
            _wasClosed = true;
            GarageSounds.Play("hatch_close", this);
        }

        if (time < 0.15)
        {
            return;
        }

        if (!_wasSliding)
        {
            _wasSliding = true;
            _closed.Visible = true;
            GarageSounds.Play("package_slide", this);
        }

        // Out of the hatch along the floor of its tunnel, then it tips over the edge and falls the last bit.
        float slide = 1 - Mathf.Pow(1 - Mathf.Clamp((float)(time - 0.15) / 0.9f, 0, 1), 2);
        float z = Mathf.Lerp(GaragePlaces.Hatch.Z + 0.02f + BoxSize.Z / 2, GaragePlaces.Package.Z, slide);
        float overEdge = Mathf.Clamp((GaragePlaces.Hatch.Z - z) / (GaragePlaces.Hatch.Z - GaragePlaces.Package.Z), 0, 1);
        float height = GaragePlaces.Hatch.Y * (1 - overEdge * overEdge);
        float tilt = Mathf.Sin(overEdge * Mathf.Pi) * 0.16f;
        Transform3D end = GetLyingTransform();
        Transform = new Transform3D(
            Basis.FromEuler(new Vector3(-tilt, 0.12f * slide, 0)),
            new Vector3(end.Origin.X, height, z));
        if (overEdge >= 1 && !_wasLanded)
        {
            _wasLanded = true;
            GarageSounds.Play("package_land", this, 0.7f);
        }

        if (time > ArriveSeconds)
        {
            HatchMoved?.Invoke(0);
            Transform = end;
            SetState(BoxState.Lying);
        }
    }

    private void Follow(float delta)
    {
        Camera3D camera = _player.Camera;
        float pitch = Mathf.Clamp(camera.GlobalRotation.X, -1.1f, 0.6f);
        var yaw = Basis.FromEuler(new Vector3(0, camera.GlobalRotation.Y, 0));
        var tilted = Basis.FromEuler(new Vector3(pitch, camera.GlobalRotation.Y, 0));
        var basis = Basis.FromEuler(new Vector3(pitch * 0.35f, camera.GlobalRotation.Y, 0));
        Vector3 wanted = camera.GlobalPosition + yaw * new Vector3(0, -0.12f, 0) + tilted * new Vector3(0, -0.42f, -0.50f);
        float share = 1 - Mathf.Exp(-22 * delta);
        GlobalTransform = GlobalTransform.InterpolateWith(new Transform3D(basis, wanted), _time < 0.25 ? share : Mathf.Max(share, 0.6f));
    }

    private void PutDown()
    {
        Camera3D camera = _player.Camera;
        var basis = Basis.FromEuler(new Vector3(0, camera.GlobalRotation.Y, 0));
        Vector3 start = _player.GlobalPosition + Vector3.Up * 0.15f;
        float needed = PutDownDistance + BoxSize.Z / 2;
        var query = PhysicsRayQueryParameters3D.Create(start, start - basis.Z * needed, Layers.Solid);
        query.Exclude = [_player.GetRid(), GetRid()];
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        float distance = hit.Count > 0 ? Mathf.Max(0.05f, hit["position"].AsVector3().DistanceTo(start) - BoxSize.Z / 2) : PutDownDistance;

        _player.Carried = null;
        AimedAt = null;
        SetState(BoxState.Lying);
        _dropFrom = GlobalPosition;
        _dropTime = 0;
        Vector3 floor = _player.GlobalPosition - basis.Z * distance;
        GlobalTransform = new Transform3D(basis, new Vector3(floor.X, 0, floor.Z));

        // Too close to the player for a solid box, otherwise it would push the player away.
        CollisionLayer = distance < 0.45f ? Layers.Usable : Layers.Solid;
        WasPutDown?.Invoke(GlobalTransform);
    }

    /// <summary>From the hands to the floor. The box itself is already there, only the picture is on its way.</summary>
    private void StepDrop(double delta)
    {
        if (_dropTime >= 1)
        {
            return;
        }

        _dropTime = Math.Min(1, _dropTime + delta / 0.28);
        float rest = 1 - (float)(_dropTime * _dropTime);
        Vector3 offset = GlobalBasis.Inverse() * (_dropFrom - GlobalPosition) * rest;
        _closed.Position = _opened.Position = _dropTime >= 1 ? Vector3.Zero : offset;
        if (_dropTime >= 1)
        {
            GarageSounds.Play("package_land", this, 0.7f);
        }
    }

    private void Open(MachineView? view)
    {
        SetState(BoxState.Opening);
        GarageSounds.Play("package_open", this);
        Unpacked?.Invoke(view);
    }

    private static MeshInstance3D CreateStandIn() => new()
    {
        Mesh = new BoxMesh { Size = BoxSize, Material = new StandardMaterial3D { AlbedoColor = new Color("a67c4e"), Roughness = 0.9f } },
        Position = Vector3.Up * BoxSize.Y / 2,
    };
}
