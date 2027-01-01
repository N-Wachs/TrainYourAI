using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// The monitor on the desk. The interface is drawn into a texture on the 3D screen and always stays there,
/// also while the player sits at the PC (see MonitorView).
/// Origin: middle of the desk at the height of its top, the screen faces +Z.
/// </summary>
public partial class ComputerStation : StaticBody3D, IUsable
{
    /// <summary>Size of the interface in its own coordinates, independent of the resolution of the texture.</summary>
    public static readonly Vector2I InterfaceSize = new(1600, 900);

    private const float ScreenWidth = 0.64f;
    private const float ScreenHeight = ScreenWidth * 9 / 16;
    private const float FrameWidth = 0.02f;

    // What the camera shows of the monitor: the whole width of the edge, above and below a bit less of it.
    private const float VisibleWidth = ScreenWidth + 2 * FrameWidth;
    private const float VisibleHeight = VisibleWidth * 9 / 16;

    private const float ScreenCenterHeight = 0.36f;
    private const float ScreenZ = -0.05f;

    private const float LightEnergy = 0.35f;

    private readonly Control _interface;
    private InterfaceViewport _viewport = null!;
    private Node3D _screenCenter = null!;
    private MeshInstance3D _screen = null!;
    private StandardMaterial3D _picture = null!;
    private OmniLight3D _light = null!;
    private float _brightness;

    public ComputerStation(Control interfaceControl)
    {
        _interface = interfaceControl;
    }

    public ComputerStation() : this(new Control())
    {
    }

    public event Action<ComputerStation>? Used;

    public string? UseHint => HasPicture ? "Use PC" : NoPictureHint;

    /// <summary>False while no PC is running, the screen is then dark.</summary>
    public bool HasPicture { get; set; } = true;

    public string NoPictureHint { get; set; } = "No picture, switch on a PC first";

    /// <summary>Where the mouse was last, in the coordinates of the interface.</summary>
    public Vector2 Mouse { get; private set; } = (Vector2)InterfaceSize / 2;

    public void Use() => Used?.Invoke(this);

    public override void _Ready()
    {
        BuildScreen();
        BuildCollision();
    }

    /// <summary>The window lives longer than the garage when a new game is started.</summary>
    public override void _ExitTree()
    {
        GetWindow().SizeChanged -= FitResolutionToWindow;
    }

    /// <summary>The picture needs a moment to appear.</summary>
    public override void _Process(double delta)
    {
        _brightness = Mathf.MoveToward(_brightness, HasPicture ? 1 : 0, (float)delta * (HasPicture ? 1.6f : 6));
        _picture.AlbedoColor = new Color(_brightness, _brightness, _brightness);
        _screen.Visible = _brightness > 0.001f;
        _light.LightEnergy = LightEnergy * _brightness;
        _viewport.RenderTargetUpdateMode = _screen.Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    /// <summary>The interface reacts to mouse and keyboard.</summary>
    public void SetInUse(bool isInUse)
    {
        _viewport.GuiDisableInput = !isInUse;
        _viewport.SetMouseInside(isInUse);
    }

    /// <summary>Passes an event to the interface. Mouse positions have to be in its coordinates.</summary>
    public void PushInput(InputEvent inputEvent)
    {
        if (inputEvent is InputEventMouse mouse)
        {
            Mouse = mouse.Position;
        }

        _viewport.SetMouseInside(true);
        _viewport.PushInput(inputEvent, true);
    }

    /// <summary>Camera position from which the monitor with its edge fills a 16:9 window, without anything around it.</summary>
    public Transform3D GetViewingPosition(float verticalFovDegrees, float windowAspect)
    {
        float halfViewHeight = Mathf.Tan(Mathf.DegToRad(verticalFovDegrees) / 2);
        float distanceForHeight = VisibleHeight / 2 / halfViewHeight;
        float distanceForWidth = VisibleWidth / 2 / (halfViewHeight * windowAspect);
        Transform3D screen = _screenCenter.GlobalTransform;
        return screen.TranslatedLocal(new Vector3(0, 0, Mathf.Max(distanceForHeight, distanceForWidth)));
    }

    /// <summary>Where a ray from the camera hits the interface. Can be outside of it, null if it never hits.</summary>
    public Vector2? FindInterfacePosition(Vector3 rayOrigin, Vector3 rayDirection)
    {
        Transform3D toScreen = _screenCenter.GlobalTransform.AffineInverse();
        Vector3 origin = toScreen * rayOrigin;
        Vector3 direction = toScreen.Basis * rayDirection;
        if (direction.Z >= -0.0001f)
        {
            return null;
        }

        Vector3 hit = origin - direction * (origin.Z / direction.Z);
        return new Vector2(
            (hit.X / ScreenWidth + 0.5f) * InterfaceSize.X,
            (0.5f - hit.Y / ScreenHeight) * InterfaceSize.Y);
    }

    /// <summary>The place in the garage where a point of the interface is shown.</summary>
    public Vector3 GetWorldPosition(Vector2 interfacePosition)
    {
        return _screenCenter.GlobalTransform * new Vector3(
            (interfacePosition.X / InterfaceSize.X - 0.5f) * ScreenWidth,
            (0.5f - interfacePosition.Y / InterfaceSize.Y) * ScreenHeight,
            0);
    }

    /// <summary>One pixel of the texture is one pixel of the window while sitting at the PC, so text stays sharp.</summary>
    private void FitResolutionToWindow()
    {
        Vector2I window = GetWindow().Size;
        float visiblePixelWidth = Mathf.Min(window.X, window.Y * 16f / 9);
        int width = Mathf.Max(640, Mathf.RoundToInt(visiblePixelWidth * ScreenWidth / VisibleWidth));
        _viewport.Size = new Vector2I(width, Mathf.RoundToInt(width * 9f / 16));
    }

    private void BuildScreen()
    {
        _viewport = new InterfaceViewport
        {
            Size = InterfaceSize,
            Size2DOverride = InterfaceSize,
            Size2DOverrideStretch = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false,
            GuiDisableInput = true,
        };

        AddChild(_viewport);
        _viewport.AddChild(_interface);
        FitResolutionToWindow();
        GetWindow().SizeChanged += FitResolutionToWindow;

        _screenCenter = new Node3D { Position = new Vector3(0, ScreenCenterHeight, ScreenZ) };
        AddChild(_screenCenter);
        _picture = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoTexture = _viewport.GetTexture(),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
        };
        _screen = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(ScreenWidth, ScreenHeight) },
            MaterialOverride = _picture,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _screenCenter.AddChild(_screen);
        _light = new OmniLight3D
        {
            Position = new Vector3(0, 0, 0.25f),
            LightColor = new Color("a9bff5"),
            LightEnergy = LightEnergy,
            OmniRange = 1.8f,
        };
        _screenCenter.AddChild(_light);
    }

    /// <summary>The model of the monitor belongs to the room, here is only what the crosshair can hit.</summary>
    private void BuildCollision()
    {
        var size = new Vector3(ScreenWidth + 2 * FrameWidth, ScreenHeight + 2 * FrameWidth, 0.05f);
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = size },
            Position = new Vector3(0, ScreenCenterHeight, ScreenZ - size.Z / 2),
        });

        // Keyboard and mouse belong to the PC as well.
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(0.75f, 0.03f, 0.25f) },
            Position = new Vector3(0.08f, 0.015f, 0.31f),
        });
    }
}
