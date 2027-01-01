using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>What gets an outline.</summary>
/// <param name="Root">All visible shapes below it, or the place of the simple shape.</param>
/// <param name="Simple">For objects without an own model.</param>
public sealed record OutlineTarget(Node3D Root, Mesh? Simple = null, Vector3 Offset = default);

/// <summary>
/// Thin lines around objects that players look at. Copies of the shapes are drawn into a second picture that only knows which
/// object is where. A shader then draws the lines beside them in the real picture. Several players are rings around each other.
/// </summary>
public partial class Outlines : Node3D
{
    public const int MostPlayers = 4;

    /// <summary>Only the camera of the second picture sees this layer.</summary>
    public const uint Layer = 1u << 19;

    /// <summary>In pixels of a window with a height of 900.</summary>
    private const float LineWidth = 3;

    private const string MaskCode = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, fog_disabled;
        uniform float object_number;
        uniform float players;
        varying float far;
        void vertex() { far = -(MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z; }
        void fragment() { ALBEDO = vec3(players / 16.0, far / 20.0, object_number / 32.0); }
        """;

    private const string LineCode = """
        shader_type spatial;
        render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;
        uniform sampler2D mask : filter_nearest, repeat_disable;
        uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
        uniform vec4 area = vec4(0.0, 0.0, 1.0, 1.0);
        uniform float line_width = 3.0;
        uniform int most_lines = 1;
        uniform vec4 colors[4] : source_color;

        void vertex() {
            vec2 place = mix(area.xy, area.zw, UV);
            // The picture is upside down at this point.
            POSITION = vec4(place * 2.0 - 1.0, 1.0, 1.0);
        }

        void fragment() {
            vec2 pixel = 1.0 / VIEWPORT_SIZE;
            vec3 own = texture(mask, SCREEN_UV).rgb;
            float reach = line_width * float(most_lines) + 0.5;
            int steps = int(ceil(reach));
            float nearest = reach + 1.0;
            float players = 0.0;
            for (int y = -steps; y <= steps; y++) {
                for (int x = -steps; x <= steps; x++) {
                    float distance_here = length(vec2(float(x), float(y)));
                    if (distance_here >= nearest) {
                        continue;
                    }
                    vec2 place = SCREEN_UV + vec2(float(x), float(y)) * pixel;
                    vec3 found = textureLod(mask, place, 0.0).rgb;
                    // Nothing there, the same object, or something behind the object of this pixel.
                    if (found.r < 0.01 || (own.r > 0.01 && (abs(found.b - own.b) < 0.01 || found.g > own.g))) {
                        continue;
                    }
                    // Something stands in front of it.
                    vec4 view = INV_PROJECTION_MATRIX * vec4(place * 2.0 - 1.0, textureLod(scene_depth, place, 0.0).r, 1.0);
                    if (-view.z / view.w < found.g * 20.0 - 0.06) {
                        continue;
                    }
                    nearest = distance_here;
                    players = found.r;
                }
            }

            int bits = int(round(players * 16.0));
            float line = (nearest - 0.5) / line_width;
            int wanted = int(floor(max(line, 0.0)));
            int count = 0;
            vec4 color = vec4(0.0);
            for (int player = 0; player < 4; player++) {
                if ((bits & (1 << player)) != 0) {
                    if (count == wanted) {
                        color = colors[player];
                    }
                    count++;
                }
            }

            ALBEDO = color.rgb;
            ALPHA = bits == 0 ? 0.0 : color.a * clamp((float(count) - line) * line_width, 0.0, 1.0);
        }
        """;

    private static readonly Shader MaskShader = new() { Code = MaskCode };
    private static readonly Shader LineShader = new() { Code = LineCode };

    private readonly Dictionary<string, Shown> _shown = [];
    private readonly ShaderMaterial _lines = new() { Shader = LineShader, RenderPriority = 127 };
    private SubViewport _mask = null!;
    private Camera3D _maskCamera = null!;
    private MeshInstance3D _picture = null!;
    private int _nextNumber;

    public override void _Ready()
    {
        // After everything that moves a camera.
        ProcessPriority = 1000;
        _mask = new SubViewport
        {
            UseHdr2D = true,
            PositionalShadowAtlasSize = 0,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            GuiDisableInput = true,
        };
        AddChild(_mask);
        _maskCamera = new Camera3D
        {
            CullMask = Layer,
            PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Colors.Black,
                AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                TonemapMode = Godot.Environment.ToneMapper.Linear,
            },
        };
        _mask.AddChild(_maskCamera);
        _maskCamera.MakeCurrent();
        _picture = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One * 2 },
            MaterialOverride = _lines,
            CustomAabb = new Aabb(Vector3.One * -500, Vector3.One * 1000),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_picture);
        _lines.SetShaderParameter("mask", _mask.GetTexture());
        _lines.SetShaderParameter("colors", new Color[MostPlayers]);
    }

    /// <summary>The first colour is the innermost one.</summary>
    public void SetColors(Color[] colors) => _lines.SetShaderParameter("colors", colors);

    /// <param name="wanted">By the name of the object: what it is and a bit for every player who looks at it.</param>
    public void Show(IReadOnlyDictionary<string, (OutlineTarget Target, int Players)> wanted)
    {
        foreach ((string name, Shown old) in _shown.ToArray())
        {
            if (!wanted.TryGetValue(name, out (OutlineTarget Target, int Players) next) || next.Target.Root != old.Root || !IsInstanceValid(old.Root)
                || old.Copies.Exists(copy => !IsInstanceValid(copy)))
            {
                old.Copies.Where(IsInstanceValid).ToList().ForEach(copy => copy.QueueFree());
                _shown.Remove(name);
            }
        }

        foreach ((string name, (OutlineTarget target, int players)) in wanted)
        {
            if (!_shown.TryGetValue(name, out Shown? shown))
            {
                _shown[name] = shown = Create(target);
            }

            if (shown.Players != players)
            {
                shown.Players = players;
                shown.Material.SetShaderParameter("players", (float)players);
            }
        }
    }

    public override void _Process(double delta)
    {
        Viewport viewport = GetViewport();
        bool isNeeded = _shown.Count > 0 && viewport.GetCamera3D() != null;
        _picture.Visible = isNeeded;
        _mask.RenderTargetUpdateMode = isNeeded ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (!isNeeded)
        {
            return;
        }

        Camera3D camera = viewport.GetCamera3D();
        _maskCamera.GlobalTransform = camera.GlobalTransform;
        (_maskCamera.Fov, _maskCamera.Near, _maskCamera.Far) = (camera.Fov, camera.Near, camera.Far);

        // The shader reads both pictures pixel by pixel.
        Vector2I window = GetWindow().Size;
        Vector2I size = (Vector2I)((Vector2)window * viewport.Scaling3DScale);
        if (_mask.Size != size && size is { X: > 1, Y: > 1 })
        {
            _mask.Size = size;
        }

        int lines = _shown.Values.Max(shown => int.PopCount(shown.Players));
        float width = Math.Max(1.5f, LineWidth * size.Y / 900f);
        _lines.SetShaderParameter("line_width", width);
        _lines.SetShaderParameter("most_lines", lines);
        Rect2 area = FindArea(camera, viewport.GetVisibleRect().Size).Grow((width * lines + 2) / size.Y).Intersection(new Rect2(0, 0, 1, 1));
        _lines.SetShaderParameter("area", new Vector4(area.Position.X, area.Position.Y, area.End.X, area.End.Y));
    }

    /// <summary>The part of the picture with outlines, 0 to 1. Everything else does not have to be calculated.</summary>
    private Rect2 FindArea(Camera3D camera, Vector2 size)
    {
        Rect2? area = null;
        foreach (MeshInstance3D copy in _shown.Values.SelectMany(shown => shown.Copies).Where(copy => copy.IsInsideTree() && copy.IsVisibleInTree()))
        {
            Aabb box = copy.GetAabb();
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 place = copy.GlobalTransform * box.GetEndpoint(corner);
                if (camera.IsPositionBehind(place))
                {
                    return new Rect2(0, 0, 1, 1);
                }

                Vector2 point = camera.UnprojectPosition(place) / size;
                area = area?.Expand(point) ?? new Rect2(point, Vector2.Zero);
            }
        }

        return area ?? new Rect2(0, 0, 0, 0);
    }

    private Shown Create(OutlineTarget target)
    {
        _nextNumber = _nextNumber % 31 + 1;
        var material = new ShaderMaterial { Shader = MaskShader };
        material.SetShaderParameter("object_number", (float)_nextNumber);
        var shown = new Shown(target.Root, material);
        if (target.Simple != null)
        {
            Add(target.Root, target.Simple, target.Offset);
            return shown;
        }

        // The list first, the copies must not be copied again.
        List<MeshInstance3D> shapes = [.. target.Root.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>()];
        if (target.Root is MeshInstance3D own)
        {
            shapes.Add(own);
        }

        foreach (MeshInstance3D shape in shapes.Where(shape => shape.Mesh != null && shape.Layers != Layer))
        {
            Add(shape, shape.Mesh, Vector3.Zero);
        }

        return shown;

        void Add(Node3D parent, Mesh mesh, Vector3 offset)
        {
            var copy = new MeshInstance3D
            {
                Mesh = mesh,
                MaterialOverride = material,
                Layers = Layer,
                Position = offset,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
            };
            parent.AddChild(copy);
            shown.Copies.Add(copy);
        }
    }

    private sealed class Shown(Node3D root, ShaderMaterial material)
    {
        public Node3D Root { get; } = root;

        public ShaderMaterial Material { get; } = material;

        public List<MeshInstance3D> Copies { get; } = [];

        public int Players { get; set; }
    }
}
