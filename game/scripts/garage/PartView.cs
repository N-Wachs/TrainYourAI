using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>One part in 3D: its fans turn, its lights glow, the mouse can find it and its model name stands on it.</summary>
public partial class PartView : Node3D
{
    private const float FanSpeed = 24;

    private readonly List<Node3D> _fans = [];
    private readonly List<(BaseMaterial3D Material, float Energy)> _glows = [];
    private readonly List<GeometryInstance3D> _shapes = [];
    private readonly bool _isFirstPc;
    private readonly string _name;
    private CollisionShape3D? _collision;
    private float _fanSpeed;
    private Label3D? _label;

    public PartView(string key, PartId part, string name, bool isFirstPc)
    {
        Key = key;
        Part = part;
        _name = name;
        _isFirstPc = isFirstPc;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Model = PartModels.CreatePart(part, isFirstPc);
        AddChild(Model);
        Collect(Model);
        Box = MeasureBox(Model);
        AddName();
    }

    public PartView() : this("", new PartId(PartKinds.Cpu, 0, 0), "", false)
    {
    }

    /// <summary>The kind of the part, for GPUs with the number of the slot: "gpu0".</summary>
    public string Key { get; }

    public PartId Part { get; }

    public Node3D Model { get; }

    /// <summary>Around all visible shapes, in the coordinates of this node.</summary>
    public Aabb Box { get; }

    public void ShowText(string text)
    {
        if (_label != null && _label.Text != text)
        {
            _label.Text = text;
        }
    }

    public static string GetKey(string kind, int gpuSlot = 0) => kind == PartKinds.Gpu ? kind + gpuSlot : kind;

    public Node3D? FindNode(string name) => Model.FindChild(name, true, false) as Node3D;

    /// <summary>The mouse can hit the part. The body is a child, so it moves together with it.</summary>
    public void AddMouseBody()
    {
        var body = new PartBody(this) { CollisionLayer = Layers.Parts, CollisionMask = 0 };
        _collision = new CollisionShape3D { Shape = new BoxShape3D { Size = Box.Size.Max(Vector3.One * 0.012f) }, Position = Box.GetCenter() };
        body.AddChild(_collision);
        AddChild(body);
    }

    /// <summary>Lies over the normal materials, for glowing places and the part under the mouse.</summary>
    public void SetOverlay(Material? material)
    {
        foreach (GeometryInstance3D shape in _shapes)
        {
            shape.MaterialOverlay = material;
        }
    }

    /// <summary>Replaces all materials, for the picture of a part that is not there yet.</summary>
    public void SetOnlyMaterial(Material material)
    {
        foreach (GeometryInstance3D shape in _shapes)
        {
            shape.MaterialOverride = material;
            shape.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// <param name="speed">0 is off, 1 normal, more when it is hot.</param>
    /// <param name="light">Brightness of the lights, 0 to about 1.5.</param>
    public void Step(float delta, float speed, float light)
    {
        _fanSpeed = Mathf.MoveToward(_fanSpeed, speed, delta * (speed > _fanSpeed ? 0.8f : 0.35f));
        if (_fanSpeed > 0.001f)
        {
            foreach (Node3D fan in _fans)
            {
                // The blades of the second fan of a GPU are mirrored, it turns the other way.
                float direction = Part.Kind == PartKinds.Gpu && fan.Name == "Fan_2" ? 1 : -1;
                fan.RotateObjectLocal(Vector3.Up, direction * _fanSpeed * FanSpeed * delta);
            }
        }

        foreach ((BaseMaterial3D material, float energy) in _glows)
        {
            material.EmissionEnergyMultiplier = energy * light;
        }
    }

    public static Aabb MeasureBox(Node3D root)
    {
        Aabb? box = null;
        Measure(root, Transform3D.Identity);
        return box ?? new Aabb(-0.01f * Vector3.One, 0.02f * Vector3.One);

        void Measure(Node node, Transform3D transform)
        {
            if (node is MeshInstance3D { Mesh: not null } shape)
            {
                Aabb own = transform * shape.GetAabb();
                box = box?.Merge(own) ?? own;
            }

            foreach (Node child in node.GetChildren())
            {
                Measure(child, child is Node3D child3D ? transform * child3D.Transform : transform);
            }
        }
    }

    private void Collect(Node node)
    {
        if (node is Node3D fan && fan.Name.ToString().StartsWith("Fan", StringComparison.Ordinal))
        {
            _fans.Add(fan);
        }

        if (node is MeshInstance3D { Mesh: not null } shape)
        {
            _shapes.Add(shape);
            CollectGlows(shape);
        }

        foreach (Node child in node.GetChildren())
        {
            Collect(child);
        }
    }

    /// <summary>Every part gets its own copy of the glowing materials, so one PC can be dark while another one works.</summary>
    private void CollectGlows(MeshInstance3D shape)
    {
        for (int surface = 0; surface < shape.Mesh.GetSurfaceCount(); surface++)
        {
            string name = shape.Mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";
            if (shape.GetActiveMaterial(surface) is not BaseMaterial3D material
                || !name.StartsWith("Glow", StringComparison.Ordinal) && !material.ResourceName.StartsWith("Glow", StringComparison.Ordinal))
            {
                continue;
            }

            var copy = (BaseMaterial3D)material.Duplicate();
            copy.EmissionEnabled = true;
            shape.SetSurfaceOverrideMaterial(surface, copy);
            _glows.Add((copy, Mathf.Max(copy.EmissionEnergyMultiplier, 0.5f)));
        }
    }

    private void AddName()
    {
        if (FindNode("Label") is not { } place || _name == "")
        {
            return;
        }

        // A case has a dark display there, it shows what the PC is doing.
        bool isDisplay = Part.Kind == PartKinds.Case;
        bool isLightPart = Part is { Kind: PartKinds.Psu, Brand: 0 } or { Kind: PartKinds.Gpu, Brand: 2 } or { Kind: PartKinds.Ssd, Brand: 0 };
        _label = new Label3D
        {
            Text = isDisplay ? "" : _name,
            Font = UiStyle.CreateFont(700),
            FontSize = 48,
            OutlineSize = 0,
            PixelSize = 0.0095f / 48,
            Modulate = new Color(isDisplay ? "8fd6ff" : isLightPart ? "24272c" : "e9ecf1"),
            Shaded = !isDisplay,
            DoubleSided = false,
            Position = new Vector3(0, 0, 0.0004f),
        };
        place.AddChild(_label);
    }
}
