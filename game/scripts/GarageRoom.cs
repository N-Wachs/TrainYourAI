using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// The closed garage with all furniture. The back wall is at -Z, the garage door at +Z.
/// The bounce light is calculated in Blender (blender/room/light_bake.py) and lies in textures/room/light_*.exr,
/// the direct light of the lamps with its shadows is calculated while playing.
/// </summary>
public partial class GarageRoom : Node3D
{
    public const float Width = 6;
    public const float Depth = 7;
    public const float Height = 2.7f;
    public const float DeskHeight = 0.75f;
    public const float DeskDepth = 0.75f;
    public const int PcPlaceCount = 6;
    public const int CoolingLevelCount = 5;

    private const float WorkbenchHeight = 0.85f;
    private const float RackHeight = 0.80f;

    /// <summary>The same energies as in light_bake.py, otherwise direct and bounce light do not fit together.</summary>
    private const float LampEnergy = 17.0f;
    private const float DeskLampEnergy = 0.22f;

    private static readonly string[] LightedMeshes = ["Shell", "Fixtures", "Furniture", "Clutter"];

    private static readonly Transform3D[] PcPlaces =
    [
        new(Basis.Identity, new Vector3(0.68f, DeskHeight, -3.10f)),
        new(new Basis(Vector3.Up, Mathf.Pi), new Vector3(-2.68f, WorkbenchHeight, -1.38f)),
        new(new Basis(Vector3.Up, Mathf.Pi), new Vector3(-2.68f, WorkbenchHeight, -0.52f)),
        new(Basis.Identity, new Vector3(2.66f, RackHeight, -1.80f)),
        new(Basis.Identity, new Vector3(2.66f, RackHeight, -0.98f)),
        new(Basis.Identity, new Vector3(2.66f, RackHeight, -0.16f)),
    ];

    private readonly List<Node3D> _coolings = [];
    private readonly List<Node3D> _fans = [];
    private readonly Dictionary<int, CollisionShape3D> _coolingCollisions = [];
    private LightmapGI _bounceLight = null!;
    private LightmapGIData _lightOn = null!;
    private LightmapGIData _lightOff = null!;
    private AreaLight3D _lamp = null!;
    private SpotLight3D _deskLamp = null!;
    private OmniLight3D _emergencyLamp = null!;
    private ReflectionProbe _reflections = null!;
    private Godot.Environment _environment = null!;
    private Node3D _thermometerColumn = null!;
    private int _framesUntilReflection = -1;

    /// <summary>Middle of the desk top below the screen, the screen faces +Z.</summary>
    public static Transform3D MonitorPlace { get; } = new(Basis.Identity, new Vector3(0, DeskHeight, -3.23f));

    /// <summary>Middle of the bottom of a delivered package, on the floor in front of the hatch.</summary>
    public static Transform3D HatchPlace { get; } = new(new Basis(Vector3.Up, Mathf.Pi), new Vector3(-0.75f, 0, 3.12f));

    /// <summary>Middle of the fuse box on the door wall, +Z of this place points into the room.</summary>
    public static Transform3D FuseBoxPlace { get; } = new(new Basis(Vector3.Up, Mathf.Pi), new Vector3(2.30f, 1.50f, Depth / 2 - 0.12f));

    /// <summary>Middle of the dark field of the LED board, about 1.44 x 0.26 m, the lowest 5 cm have a print. Faces +Z.</summary>
    public static Transform3D LedBoardPlace { get; } = new(Basis.Identity, new Vector3(0, 1.93f, -Depth / 2 + 0.0595f));

    /// <summary>Middle of the thermometer on the back wall. Faces +Z.</summary>
    public static Transform3D ThermometerPlace { get; } = new(Basis.Identity, new Vector3(-1.62f, 1.62f, -Depth / 2 + 0.03f));

    public static Transform3D KeyboardPlace { get; } = new(Basis.Identity, new Vector3(-0.03f, DeskHeight, -2.92f));

    public static Transform3D MousePlace { get; } = new(new Basis(Vector3.Up, 0.12f), new Vector3(0.335f, DeskHeight + 0.0028f, -2.92f));

    /// <summary>Vent, standing fan, air conditioner, ventilation pipe, liquid cooling.</summary>
    public static IReadOnlyList<Transform3D> CoolingPlaces { get; } =
    [
        new(Basis.Identity, new Vector3(2.35f, 2.10f, -Depth / 2)),
        new(new Basis(Vector3.Up, Mathf.DegToRad(38)), new Vector3(-1.62f, 0, -2.86f)),
        new(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(-Width / 2, 2.27f, -0.80f)),
        new(Basis.Identity, new Vector3(1.60f, 2.36f, -Depth / 2)),
        new(Basis.Identity, new Vector3(1.62f, 0, -3.24f)),
    ];

    /// <summary>Turns around its local X axis, 0 = closed, positive angles open it into the room.</summary>
    public Node3D HatchFlap { get; private set; } = null!;

    /// <summary>Lever of the main fuse. Turns around its local X axis, 0 = on, -70 degrees = off. SetPower turns it as well.</summary>
    public Node3D FuseSwitch { get; private set; } = null!;

    public Node3D Monitor { get; private set; } = null!;

    public bool HasPower { get; private set; } = true;

    /// <summary>Where the origin of the case of a PC stands and how it is turned. 0 = main desk, 1 and 2 = workbench left, 3 to 5 = rack right.</summary>
    public static Transform3D PlaceOfPc(int index) => PcPlaces[index];

    public override void _Ready()
    {
        Node3D room = RoomMaterials.Load("room");
        room.Name = "Room";
        AddChild(room);
        HatchFlap = (Node3D)room.FindChild("Hatch_Flap", true, false);
        FuseSwitch = (Node3D)room.FindChild("Fuse_Switch", true, false);
        _thermometerColumn = (Node3D)room.FindChild("Fluid", true, false);

        Monitor = Place("monitor", MonitorPlace);
        Place("keyboard", KeyboardPlace);
        Place("mouse_pad", new Transform3D(Basis.Identity, new Vector3(0.335f, DeskHeight, -2.91f)));
        Place("mouse", MousePlace);
        for (int level = 0; level < CoolingLevelCount; level++)
        {
            Node3D cooling = Place($"cooling_{level + 1}", CoolingPlaces[level]);
            _coolings.Add(cooling);
            foreach (Node fan in cooling.FindChildren("Fan*", nameof(MeshInstance3D), true, false))
            {
                _fans.Add((Node3D)fan);
            }
        }

        BuildCollision();
        BuildLight();
        BuildBounceLight(room);
        SetCoolingLevel(0);
        SetTemperature(0.35f);
        SetPower(true);
    }

    public override void _Process(double delta)
    {
        if (HasPower)
        {
            foreach (Node3D fan in _fans)
            {
                if (fan.IsVisibleInTree())
                {
                    fan.RotateObjectLocal(Vector3.Up, -14 * (float)delta);
                }
            }
        }

        // The reflections are only drawn again when the light has changed.
        if (_framesUntilReflection >= 0 && _framesUntilReflection-- == 0)
        {
            _reflections.UpdateMode = ReflectionProbe.UpdateModeEnum.Once;
        }
    }

    /// <summary>Shows the cooling up to this level (0 to 4): vent, standing fan, air conditioner, ventilation pipe, liquid cooling.</summary>
    public void SetCoolingLevel(int level)
    {
        for (int index = 0; index < _coolings.Count; index++)
        {
            _coolings[index].Visible = index <= level;
        }

        foreach ((int index, CollisionShape3D shape) in _coolingCollisions)
        {
            shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, index > level);
        }

        RefreshReflections();
    }

    /// <summary>Without power only the emergency lamp next to the fuse box and the evening light of the door windows are left.</summary>
    public void SetPower(bool isOn)
    {
        HasPower = isOn;
        _lamp.Visible = isOn;
        _deskLamp.Visible = isOn;
        _emergencyLamp.Visible = !isOn;
        _bounceLight.LightData = isOn ? _lightOn : _lightOff;
        _environment.AmbientLightColor = isOn ? new Color("ffe0bd") : new Color("8f8fae");
        _environment.AmbientLightEnergy = isOn ? 0.30f : 0.07f;
        SetGlow("GlowLamp", isOn ? 3.2f : 0);
        SetGlow("GlowDesk", isOn ? 3.0f : 0);
        SetGlow("GlowEmergency", isOn ? 0.25f : 2.5f);
        SetGlow("GlowGreen", isOn ? 1.4f : 0);
        SetGlow("GlowRed", isOn ? 1.4f : 0);
        SetGlow("GlowCyan", isOn ? 1.4f : 0);
        FuseSwitch.Rotation = new Vector3(isOn ? 0 : Mathf.DegToRad(-70), 0, 0);
        RefreshReflections();
    }

    /// <summary>Red column of the thermometer: 0 = 0 degrees, 1 = 60 degrees.</summary>
    public void SetTemperature(float share)
    {
        _thermometerColumn.Scale = new Vector3(1, Mathf.Clamp(share, 0.02f, 1), 1);
    }

    private static void SetGlow(string material, float energy)
    {
        ((StandardMaterial3D)RoomMaterials.Get(material)!).EmissionEnergyMultiplier = energy;
    }

    private Node3D Place(string model, Transform3D place)
    {
        Node3D node = RoomMaterials.Load(model);
        node.Transform = place;
        AddChild(node);
        return node;
    }

    private void BuildLight()
    {
        _lamp = new AreaLight3D
        {
            Position = new Vector3(0, 2.435f, 0.3f),
            RotationDegrees = new Vector3(-90, 0, 0),
            AreaSize = new Vector2(1.2f, 0.13f),
            AreaNormalizeEnergy = true,
            AreaRange = 9,
            AreaAttenuation = 2,
            LightEnergy = LampEnergy,
            LightColor = new Color(1.0f, 0.875f, 0.71f),
            LightSize = 0.35f,
            LightSpecular = 0.8f,
            ShadowEnabled = true,
            ShadowBias = 0.03f,
            ShadowNormalBias = 1.2f,
        };
        AddChild(_lamp);

        _deskLamp = new SpotLight3D
        {
            Transform = new Transform3D(Basis.LookingAt(new Vector3(0.445f, -0.84f, 0.31f)), new Vector3(-0.60f, 1.195f, -3.20f)),
            SpotAngle = 62,
            SpotAngleAttenuation = 0.7f,
            SpotAttenuation = 2,
            SpotRange = 3,
            LightEnergy = DeskLampEnergy,
            LightColor = new Color(1.0f, 0.72f, 0.42f),
            LightSize = 0.02f,
            ShadowEnabled = true,
            ShadowBias = 0.02f,
        };
        AddChild(_deskLamp);

        _emergencyLamp = new OmniLight3D
        {
            // A bit in front of the lamp, otherwise the fuse box would only get light from the side.
            Position = new Vector3(2.62f, 2.10f, Depth / 2 - 0.45f),
            LightColor = new Color("ff8646"),
            LightEnergy = 0.16f,
            OmniRange = 5,
            OmniAttenuation = 2,
        };
        AddChild(_emergencyLamp);

        _reflections = new ReflectionProbe
        {
            Position = new Vector3(0, Height / 2, 0),
            Size = new Vector3(Width + 0.02f, Height + 0.02f, Depth + 0.02f),
            OriginOffset = new Vector3(0, 0.15f, 0),
            BoxProjection = true,
            Interior = true,
            EnableShadows = true,
            AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Always,
            MaxDistance = 12,
        };
        AddChild(_reflections);

        // Linear tone mapping: the monitor then has the same colours in the room and on the interface.
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            SsaoEnabled = true,
            SsaoRadius = 0.35f,
            SsaoIntensity = 1.6f,
            SsaoPower = 1.4f,
            SsaoLightAffect = 0.12f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowStrength = 0.9f,
            GlowBloom = 0,
            GlowHdrThreshold = 1.05f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
        };
        AddChild(new WorldEnvironment { Environment = _environment });
    }

    /// <summary>Light pictures from Blender as lightmaps of the engine.</summary>
    private void BuildBounceLight(Node3D room)
    {
        _bounceLight = new LightmapGI { Name = "BounceLight" };
        _lightOn = LoadBounceLight(room, "light_on");
        _lightOff = LoadBounceLight(room, "light_off");
        RenderingServer.LightmapsSetBicubicFilter(true);
        RenderingServer.PositionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftMedium);
        AddChild(_bounceLight);
    }

    private static LightmapGIData LoadBounceLight(Node3D room, string pictures)
    {
        var images = new Godot.Collections.Array<Image>();
        var data = new LightmapGIData();
        for (int index = 0; index < LightedMeshes.Length; index++)
        {
            images.Add(GD.Load<Texture2D>($"res://textures/room/{pictures}_{index}.exr").GetImage());
            Node mesh = room.FindChild(LightedMeshes[index], true, false);
            data.AddUser($"../{room.Name}/{room.GetPathTo(mesh)}", new Rect2(0, 0, 1, 1), index, -1);
        }

        var layers = new Texture2DArray();
        layers.CreateFromImages(images);
        data.LightmapTextures = [layers];
        return data;
    }

    /// <summary>Draws the reflections of the room again, for example after a new PC was placed.</summary>
    public void RefreshReflections()
    {
        _reflections.UpdateMode = ReflectionProbe.UpdateModeEnum.Always;
        _framesUntilReflection = 12;
    }

    /// <summary>Simple boxes for walking, the models themselves are too fine for that.</summary>
    private void BuildCollision()
    {
        const float wall = 0.2f;
        var body = new StaticBody3D { Name = "Collision" };
        AddChild(body);
        AddBox(new(0, -wall / 2, 0), new(Width + 2 * wall, wall, Depth + 2 * wall));
        AddBox(new(0, Height + wall / 2, 0), new(Width + 2 * wall, wall, Depth + 2 * wall));
        AddBox(new(-(Width + wall) / 2, Height / 2, 0), new(wall, Height, Depth));
        AddBox(new((Width + wall) / 2, Height / 2, 0), new(wall, Height, Depth));
        AddBox(new(0, Height / 2, -(Depth + wall) / 2), new(Width, Height, wall));
        AddBox(new(0, Height / 2, (Depth + wall) / 2 - 0.04f), new(Width, Height, wall));

        // Full height below the tables, so the player does not crawl under them.
        AddBox(new(0, DeskHeight / 2, -3.12f), new(2.0f, DeskHeight, 0.75f));
        AddBox(new(-2.65f, WorkbenchHeight / 2, -0.80f), new(0.70f, WorkbenchHeight, 2.37f));
        AddBox(new(2.63f, RackHeight / 2, -0.98f), new(0.70f, RackHeight, 2.70f));
        AddBox(new(2.63f, 1.90f, -0.98f), new(0.66f, 0.50f, 2.70f));
        AddBox(new(-2.77f, 1, 1.70f), new(0.46f, 2, 1.54f));
        AddBox(new(-2.70f, 0.3f, 3.05f), new(0.50f, 0.6f, 0.60f));
        AddBox(new(2.62f, 0.4f, 0.98f), new(0.64f, 0.8f, 0.64f));
        AddBox(new(2.70f, 0.35f, 2.05f), new(0.56f, 0.7f, 1.40f));
        AddBox(new(2.87f, 1.55f, 2.25f), new(0.26f, 0.9f, 1.75f));

        // Only the two coolings on the floor are in the way.
        _coolingCollisions[1] = AddBox(new(-1.62f, 0.65f, -2.86f), new(0.34f, 1.3f, 0.34f));
        _coolingCollisions[4] = AddBox(new(1.62f, 0.63f, -3.24f), new(0.64f, 1.26f, 0.50f));
        return;

        CollisionShape3D AddBox(Vector3 center, Vector3 size)
        {
            var shape = new CollisionShape3D { Position = center, Shape = new BoxShape3D { Size = size } };
            body.AddChild(shape);
            return shape;
        }
    }
}
