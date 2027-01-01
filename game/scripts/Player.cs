using Godot;
using TrainYourAI.Game.Garage;

namespace TrainYourAI.Game;

/// <summary>Walks, looks around and finds the object under the crosshair.</summary>
public partial class Player : CharacterBody3D
{
    private const float WalkSpeed = 2.8f;
    private const float Acceleration = 18f;
    private const float Gravity = 9.8f;
    private const float EyeHeight = 1.65f;
    private const float BodyRadius = 0.25f;
    private const float BodyHeight = 1.8f;
    private const float UseDistance = 1.9f;
    private const float RadiansPerPixel = 0.0022f;

    private const float StepLength = 0.75f;
    private const float HeadUpDown = 0.013f;
    private const float HeadSideways = 0.007f;

    private float _yaw;
    private float _pitch;
    private float _walkedDistance;
    private float _headStrength;
    private SpotLight3D _light = null!;

    public Camera3D Camera { get; private set; } = null!;

    /// <summary>False while the player sits at a PC or works on an open one.</summary>
    public bool HasControl { get; set; } = true;

    public IUsable? Target { get; private set; }

    /// <summary>The package in the hands. It is then the target, whatever the player looks at.</summary>
    public PackageBox? Carried { get; set; }

    /// <summary>View direction in radians.</summary>
    public float Yaw => _yaw;

    public float Pitch => _pitch;

    public float MouseSpeed { get; set; } = 1;

    public bool HasHeadMovement { get; set; } = true;

    /// <summary>The light of the phone, for the way to the fuse box in the dark.</summary>
    public bool HasLight
    {
        set => _light.Visible = value;
    }

    /// <summary>One foot touches the floor.</summary>
    public event Action? Stepped;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = BodyRadius, Height = BodyHeight },
            Position = new Vector3(0, BodyHeight / 2, 0),
        });

        // The camera follows the body itself in every frame, so looking around has no delay.
        Camera = new Camera3D
        {
            TopLevel = true,
            Fov = 75,
            Near = 0.03f,
            PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
        };
        AddChild(Camera);
        _light = new SpotLight3D
        {
            Position = new Vector3(0.16f, -0.18f, 0),
            LightColor = new Color("e6eeff"),
            LightEnergy = 1.8f,
            SpotRange = 10,
            SpotAngle = 32,
            SpotAngleAttenuation = 1.6f,
            Visible = false,
        };
        Camera.AddChild(_light);
        PlaceCamera(0);
        Camera.MakeCurrent();
    }

    /// <summary>Stands somewhere else at once.</summary>
    public void PlaceAt(Vector3 position, Vector3 lookAt)
    {
        GlobalPosition = position;
        Velocity = Vector3.Zero;
        Target = null;
        ResetPhysicsInterpolation();
        LookAtPoint(lookAt);
        PlaceCamera(0);
    }

    /// <summary>Sets the view direction in degrees, 0 looks at the back wall.</summary>
    public void LookTowards(float yawDegrees, float pitchDegrees)
    {
        _yaw = Mathf.DegToRad(yawDegrees);
        _pitch = Mathf.DegToRad(pitchDegrees);
    }

    /// <summary>Looks exactly at a point in the garage.</summary>
    public void LookAtPoint(Vector3 point)
    {
        Vector3 direction = point - (GlobalPosition + Vector3.Up * EyeHeight);
        _yaw = Mathf.Atan2(-direction.X, -direction.Z);
        _pitch = Mathf.Atan2(direction.Y, new Vector2(direction.X, direction.Z).Length());
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (!HasControl)
        {
            return;
        }

        if (inputEvent is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            _yaw -= motion.ScreenRelative.X * RadiansPerPixel * MouseSpeed;
            _pitch = Mathf.Clamp(_pitch - motion.ScreenRelative.Y * RadiansPerPixel * MouseSpeed, -1.5f, 1.5f);
        }
        else if (inputEvent.IsActionPressed(InputActions.Use) && Target is { UseHint: not null })
        {
            GetViewport().SetInputAsHandled();
            Target.Use();
        }
        else if (inputEvent.IsActionPressed(InputActions.UseSecond) && Target is { SecondHint: not null })
        {
            GetViewport().SetInputAsHandled();
            Target.UseSecond();
        }
    }

    public override void _Process(double delta)
    {
        PlaceCamera((float)delta);
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector2 input = HasControl
            ? Input.GetVector(InputActions.Left, InputActions.Right, InputActions.Forward, InputActions.Backward)
            : Vector2.Zero;
        Vector3 wanted = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, _yaw) * WalkSpeed;
        Vector3 horizontal = new Vector3(Velocity.X, 0, Velocity.Z).MoveToward(wanted, Acceleration * (float)delta);
        float vertical = IsOnFloor() ? 0 : Velocity.Y - Gravity * (float)delta;
        Velocity = new Vector3(horizontal.X, vertical, horizontal.Z);
        MoveAndSlide();

        IUsable? found = HasControl ? FindTarget() : null;
        if (Carried != null)
        {
            Carried.AimedAt = found;
            found = HasControl ? Carried : null;
        }

        Target = found;
    }

    private void PlaceCamera(float delta)
    {
        Vector3 feet = GetGlobalTransformInterpolated().Origin;
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        int stepsBefore = Mathf.FloorToInt(_walkedDistance / StepLength);
        _walkedDistance += speed * delta;
        if (speed > 0.5f && Mathf.FloorToInt(_walkedDistance / StepLength) > stepsBefore)
        {
            Stepped?.Invoke();
        }

        float wantedStrength = HasHeadMovement && HasControl ? speed / WalkSpeed : 0;
        _headStrength = Mathf.MoveToward(_headStrength, wantedStrength, delta * 5);
        float phase = _walkedDistance / StepLength * Mathf.Pi;
        var basis = Basis.FromEuler(new Vector3(_pitch, _yaw, 0));
        Vector3 head = Vector3.Up * -Mathf.Abs(Mathf.Cos(phase)) * HeadUpDown + basis.X * Mathf.Sin(phase) * HeadSideways;
        Camera.GlobalTransform = new Transform3D(basis, feet + Vector3.Up * EyeHeight + head * _headStrength);
    }

    private IUsable? FindTarget()
    {
        Vector3 start = Camera.GlobalPosition;
        Vector3 end = start - Camera.GlobalBasis.Z * UseDistance;
        var query = PhysicsRayQueryParameters3D.Create(start, end, Layers.Solid | Layers.Usable);
        query.Exclude = [GetRid()];
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0 ? hit["collider"].AsGodotObject() as IUsable : null;
    }
}
