using System.Text.Json;
using Godot;
using TrainYourAI.Game.Garage;

namespace TrainYourAI.Game;

/// <summary>
/// One of the garages with all its furniture, built from its model and its plan. The back wall is at -Z, the garage door at +Z.
/// The bounce light is calculated in Blender (blender/room/light_bake.py) and lies in textures/room/garage_1 to garage_3,
/// the direct light of the lamps with its shadows is calculated while playing.
/// </summary>
public partial class GarageRoom : Node3D
{
    /// <summary>Size of the first garage, RoomMaterials makes the walls for it. The other rooms change their copies.</summary>
    public const float Width = 6;
    public const float Depth = 7;
    public const float Height = 2.7f;
    public const int CoolingLevelCount = 5;

    /// <summary>Beyond this distance a lamp gives a rack only some percent of its light.</summary>
    private const float RackLampDistance = 5.5f;

    // The lamps are spotlights that shine almost to the side. Area lights would look a bit softer, but three of them
    // take more than half of the time of a frame. With these values the room is as bright as with area lights.
    private const float LampAngle = 85;
    private const float LampAngleAttenuation = 1;
    private const float LampEnergyFactor = 1.2f;
    private const float LampShadowSize = 0.1f;

    /// <summary>
    /// Rails and the cable tray close to the ceiling lie beside the light of the spotlights and would be black.
    /// One weak light without shadows in the middle of the room only reaches the fixtures.
    /// </summary>
    private const float FixtureLightEnergy = 0.4f;
    private const float FixtureLightHeight = 1.7f;

    private static readonly string[] LightedMeshes = ["Shell", "Fixtures", "Furniture", "Clutter"];

    private readonly RoomPlan _plan;
    private readonly List<Node3D> _coolings = [];
    private readonly List<Node3D> _fans = [];
    private readonly List<(int Cooling, CollisionShape3D Shape)> _coolingCollisions = [];
    private readonly List<SpotLight3D> _lamps = [];
    private OmniLight3D _fixtureLight = null!;
    private LightmapGI _bounceLight = null!;
    private LightmapGIData _lightOn = null!;
    private LightmapGIData _lightOff = null!;
    private SpotLight3D _deskLamp = null!;
    private OmniLight3D _emergencyLamp = null!;
    private ReflectionProbe _reflections = null!;
    private Godot.Environment _environment = null!;
    private Node3D _thermometerColumn = null!;
    private int _framesUntilReflection = -1;

    public GarageRoom(RoomPlan plan)
    {
        _plan = plan;
        GaragePlaces.Plan = plan;
    }

    public GarageRoom() : this(RoomPlan.Load(1))
    {
    }

    /// <summary>Middle of the dark field of the LED board, about 1.44 x 0.26 m, the lowest 5 cm have a print. Faces +Z.</summary>
    public static Transform3D LedBoardPlace => GaragePlaces.Plan.GetPlace("Place_LedBoard");

    public RoomPlan Plan => _plan;

    /// <summary>Turns around its local X axis, 0 = closed, positive angles open it into the room.</summary>
    public Node3D HatchFlap { get; private set; } = null!;

    /// <summary>Lever of the main fuse. Turns around its local X axis, 0 = on, -70 degrees = off. SetPower turns it as well.</summary>
    public Node3D FuseSwitch { get; private set; } = null!;

    public Node3D Monitor { get; private set; } = null!;

    public bool HasPower { get; private set; } = true;

    public override void _Ready()
    {
        Node3D room = LoadRoom();
        HatchFlap = (Node3D)room.FindChild("Hatch_Flap", true, false);
        FuseSwitch = (Node3D)room.FindChild("Fuse_Switch", true, false);
        _thermometerColumn = (Node3D)room.FindChild("Fluid", true, false);

        Monitor = Place("monitor", "Place_Monitor");
        Place("keyboard", "Place_Keyboard");
        Place("mouse_pad", "Place_MousePad");
        Place("mouse", "Place_Mouse");
        for (int number = 1; number <= CoolingLevelCount; number++)
        {
            Node3D cooling = Place($"cooling_{number}", $"Place_Cooling{number}");
            _coolings.Add(cooling);
            foreach (Node fan in cooling.FindChildren("Fan*", nameof(MeshInstance3D), true, false))
            {
                // A moving shadow would make every lamp draw all its shadows again in every frame.
                ((MeshInstance3D)fan).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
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

    /// <summary>
    /// Shows the cooling up to this level (0 to 4): vent, standing fan, air conditioner, ventilation pipe, liquid cooling.
    /// Higher levels are only stronger.
    /// </summary>
    public void SetCoolingLevel(int level)
    {
        for (int index = 0; index < _coolings.Count; index++)
        {
            _coolings[index].Visible = index <= level;
        }

        foreach ((int cooling, CollisionShape3D shape) in _coolingCollisions)
        {
            shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, cooling > level + 1);
        }

        RefreshReflections();
    }

    /// <summary>Without power only the emergency lamp next to the fuse box and the evening light of the door windows are left.</summary>
    public void SetPower(bool isOn)
    {
        HasPower = isOn;
        SetLamps(isOn);
        _emergencyLamp.Visible = !isOn;
        SetGlow("GlowEmergency", isOn ? 0.25f : 2.5f);
        SetGlow("GlowGreen", isOn ? 1.4f : 0);
        SetGlow("GlowRed", isOn ? 1.4f : 0);
        SetGlow("GlowCyan", isOn ? 1.4f : 0);
        FuseSwitch.Rotation = new Vector3(isOn ? 0 : Mathf.DegToRad(-70), 0, 0);
        RefreshReflections();
    }

    /// <summary>Only the light of the lamps, for a blink while the power is still there.</summary>
    public void SetLamps(bool isOn)
    {
        foreach (SpotLight3D lamp in _lamps)
        {
            lamp.Visible = isOn;
        }

        _fixtureLight.Visible = isOn;

        _deskLamp.Visible = isOn;
        _bounceLight.LightData = isOn ? _lightOn : _lightOff;
        _environment.AmbientLightColor = isOn ? new Color("ffe0bd") : new Color("8f8fae");
        _environment.AmbientLightEnergy = isOn ? 0.30f : 0.07f;
        SetGlow("GlowLamp", isOn ? 3.2f : 0);
        SetGlow("GlowDesk", isOn ? 3.0f : 0);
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

    private Node3D Place(string model, string place)
    {
        Node3D node = RoomMaterials.Load(model);
        node.Transform = _plan.GetPlace(place);
        AddChild(node);
        return node;
    }

    /// <summary>Not with RoomMaterials.Load, that would keep the models of all rooms in memory.</summary>
    private Node3D LoadRoom()
    {
        using PackedScene scene = ResourceLoader.Load<PackedScene>($"res://models/room/garage_{_plan.Number}.glb");
        Node3D room = scene.Instantiate<Node3D>();
        room.Name = "Room";
        AddChild(room);
        RoomMaterials.Apply(room);
        ((MeshInstance3D)room.FindChild("Fixtures", true, false)).Layers = DrawLayers.Room | DrawLayers.Fixtures;
        var walls = _plan.WallMaterials.ToDictionary(wall => wall.Key, wall => CreateWall(wall.Key, wall.Value));
        var shell = (MeshInstance3D)room.FindChild("Shell", true, false);
        for (int surface = 0; surface < shell.Mesh.GetSurfaceCount(); surface++)
        {
            if (walls.TryGetValue(shell.Mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "", out ShaderMaterial? wall))
            {
                shell.SetSurfaceOverrideMaterial(surface, wall);
            }
        }

        return room;
    }

    /// <summary>The wall of the first garage with the size, stains and colours of this room.</summary>
    private static ShaderMaterial CreateWall(string name, Dictionary<string, JsonElement> values)
    {
        var material = (ShaderMaterial)RoomMaterials.Get(name)!.Duplicate();
        foreach ((string key, JsonElement value) in values)
        {
            if (key == "mask")
            {
                material.SetShaderParameter(key, LoadTexture(value.GetString()!));
            }
            else if (key == "texture")
            {
                material.SetShaderParameter("base_color", LoadTexture(value.GetString() + "_a"));
                material.SetShaderParameter("base_normal", LoadTexture(value.GetString() + "_n"));
                material.SetShaderParameter("base_rough", LoadTexture(value.GetString() + "_r"));
            }
            else
            {
                material.SetShaderParameter(key, RoomPlan.ReadValue(value));
            }
        }

        return material;
    }

    private static Texture2D LoadTexture(string name) => GD.Load<Texture2D>($"res://textures/room/{name}.png");

    private void BuildLight()
    {
        foreach (LampPlan plan in _plan.Lamps)
        {
            var lamp = new SpotLight3D
            {
                Position = plan.Position,
                RotationDegrees = plan.RotationDegrees,
                SpotAngle = LampAngle,
                SpotAngleAttenuation = LampAngleAttenuation,
                SpotRange = plan.Range,
                SpotAttenuation = plan.Attenuation,
                LightEnergy = plan.Energy * LampEnergyFactor,
                LightColor = plan.Color,
                LightSize = LampShadowSize,
                LightSpecular = plan.Specular,
                LightCullMask = IsNearRack(plan) ? DrawLayers.Room | DrawLayers.Racks : DrawLayers.Room,
                ShadowEnabled = true,
                ShadowBias = 0.03f,
                ShadowNormalBias = 1.2f,
            };
            _lamps.Add(lamp);
            AddChild(lamp);
        }

        _fixtureLight = new OmniLight3D
        {
            Position = new Vector3(0, FixtureLightHeight, 0),
            OmniRange = _plan.Size.Length(),
            OmniAttenuation = 0.5f,
            LightEnergy = FixtureLightEnergy,
            LightColor = _plan.Lamps[0].Color,
            LightSpecular = 0.5f,
            LightCullMask = DrawLayers.Fixtures,
        };
        AddChild(_fixtureLight);

        DeskLampPlan desk = _plan.DeskLamp;
        _deskLamp = new SpotLight3D
        {
            Transform = new Transform3D(Basis.LookingAt(desk.Direction), desk.Position),
            SpotAngle = desk.Angle,
            SpotAngleAttenuation = desk.AngleAttenuation,
            SpotAttenuation = desk.Attenuation,
            SpotRange = desk.Range,
            LightEnergy = desk.Energy,
            LightColor = desk.Color,
            LightSize = desk.LightSize,
            ShadowEnabled = true,
            ShadowBias = 0.02f,
        };
        AddChild(_deskLamp);

        // A bit in front of its model, otherwise the fuse box would only get light from the side.
        EmergencyLampPlan emergency = _plan.EmergencyLamp;
        _emergencyLamp = new OmniLight3D
        {
            Position = emergency.Position,
            LightColor = emergency.Color,
            LightEnergy = emergency.Energy,
            OmniRange = emergency.Range,
            OmniAttenuation = 2,
        };
        AddChild(_emergencyLamp);

        ReflectionPlan reflections = _plan.ReflectionProbe;
        _reflections = new ReflectionProbe
        {
            Position = reflections.Position,
            Size = reflections.Size,
            OriginOffset = reflections.OriginOffset,
            BoxProjection = true,
            Interior = true,
            EnableShadows = true,
            AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Always,
            MaxDistance = reflections.MaxDistance,
            CullMask = 0xFFFFF & ~Outlines.Layer,
        };
        AddChild(_reflections);

        // Linear tone mapping: the monitor then has the same colours in the room and on the interface.
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            // Hardly visible next to the baked light, but costs almost 1 ms per frame.
            SsaoEnabled = false,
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

    private bool IsNearRack(LampPlan lamp) => _plan.Racks.Any(rack => _plan.GetPlace(rack).Origin.DistanceTo(lamp.Position) < RackLampDistance);

    /// <summary>Light pictures from Blender as lightmaps of the engine.</summary>
    private void BuildBounceLight(Node3D room)
    {
        _bounceLight = new LightmapGI { Name = "BounceLight" };
        _lightOn = LoadBounceLight(room, "light_on");
        _lightOff = LoadBounceLight(room, "light_off");
        RenderingServer.LightmapsSetBicubicFilter(true);
        RenderingServer.PositionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftLow);
        AddChild(_bounceLight);
    }

    private LightmapGIData LoadBounceLight(Node3D room, string pictures)
    {
        var images = new Godot.Collections.Array<Image>();
        var data = new LightmapGIData();
        for (int index = 0; index < LightedMeshes.Length; index++)
        {
            using Texture2D picture = GD.Load<Texture2D>($"res://textures/room/garage_{_plan.Number}/{pictures}_{index}.exr");
            images.Add(picture.GetImage());
            Node mesh = room.FindChild(LightedMeshes[index], true, false);
            data.AddUser($"../{room.Name}/{room.GetPathTo(mesh)}", new Rect2(0, 0, 1, 1), index, -1);
        }

        var layers = new Texture2DArray();
        layers.CreateFromImages(images);
        data.LightmapTextures = [layers];
        RenderingServer.LightmapSetProbeBounds(data.GetRid(), new Aabb(new Vector3(-_plan.Size.X / 2, 0, -_plan.Size.Z / 2), _plan.Size));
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
        var body = new StaticBody3D { Name = "Collision" };
        AddChild(body);
        foreach (BoxPlan box in _plan.Collision)
        {
            var shape = new CollisionShape3D { Position = box.Center, Shape = new BoxShape3D { Size = box.Size } };
            body.AddChild(shape);
            if (box.Cooling is { } cooling)
            {
                _coolingCollisions.Add((cooling, shape));
            }
        }
    }
}
