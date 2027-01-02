using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>
/// Takes one picture of every model of a part or server module, for the shop and the cards of the installation view.
/// The models are loaded in the background and photographed one after the other. The pictures stay in memory, and so do the
/// loaded models, because PartModels and ServerMaterials keep every scene for the next part of this kind.
/// Has to be in the tree, otherwise no picture is taken.
/// </summary>
public partial class PartPictures : Node
{
    private static readonly Vector2I Size = new(320, 220);

    /// <summary>Modules are shown larger in the shop, and their picture ends at their edges.</summary>
    private static readonly Vector2I ModuleSize = new(640, 440);

    /// <summary>Shared by the shop and the installation view, also after a new game.</summary>
    private static readonly Dictionary<string, ImageTexture> Finished = [];

    private static Godot.Environment? _light;

    private readonly List<Waiting> _waiting = [];
    private SubViewport? _studio;
    private Camera3D _camera = null!;
    private DirectionalLight3D _sun = null!;
    private Node3D? _model;

    public PartPictures()
    {
        SetProcess(false);
    }

    /// <summary>The picture of a part. While it is not taken yet, the texture is empty and fills itself later.</summary>
    public Texture2D Get(PartId part)
    {
        string name = PartModels.GetFileName(part);
        if (Finished.TryGetValue(name, out ImageTexture? picture))
        {
            return picture;
        }

        if (_waiting.Find(other => other.Name == name) is { } known)
        {
            return known.Picture;
        }

        string path = PartModels.GetPath(part);
        bool hasModel = ResourceLoader.Exists(path);
        if (hasModel)
        {
            ResourceLoader.LoadThreadedRequest(path);
        }

        picture = ImageTexture.CreateFromImage(Image.CreateEmpty(Size.X, Size.Y, true, Image.Format.Rgba8));
        _waiting.Add(new Waiting(name, part, hasModel ? path : null, picture));
        SetProcess(true);
        return picture;
    }

    /// <summary>One step per frame: put a model into the studio, or take its picture after it was drawn.</summary>
    public override void _Process(double delta)
    {
        if (_model != null)
        {
            KeepPicture();
            return;
        }

        if (_waiting.Count == 0)
        {
            _studio?.QueueFree();
            _studio = null;
            SetProcess(false);
            return;
        }

        // Models that are loaded already do not wait for the others.
        int index = _waiting.FindIndex(entry => entry.Path == null || ResourceLoader.LoadThreadedGetStatus(entry.Path) != ResourceLoader.ThreadLoadStatus.InProgress);
        if (index >= 0)
        {
            (_waiting[0], _waiting[index]) = (_waiting[index], _waiting[0]);
            PlaceModel(_waiting[0]);
        }
    }

    private void PlaceModel(Waiting next)
    {
        // The loaded scene stays in the cache of the engine as long as somebody holds it, so creating the part does not load it again.
        Resource? scene = next.Path == null ? null : ResourceLoader.LoadThreadedGet(next.Path);
        if (_studio == null)
        {
            BuildStudio();
        }

        bool isModule = next.Part.Form == PartForms.Server;
        _studio!.Size = isModule ? ModuleSize : Size;
        _model = PartModels.CreatePart(next.Part);
        GC.KeepAlive(scene);
        _studio.AddChild(_model);
        Aabb box = PartView.MeasureBox(_model);
        (Vector3 direction, Vector3 up) = GetView(next.Part);
        _camera.Position = box.GetCenter() + direction * 2;
        _camera.Basis = Basis.LookingAt(-direction, up);
        _camera.Size = MeasureHeight(box, _camera.Basis) * 1.08f;
        _sun.Basis = Basis.LookingAt(-(direction + _camera.Basis.Y * 0.8f - _camera.Basis.X * 0.7f).Normalized(), up);
        _sun.LightEnergy = isModule ? 2.2f : 1.3f;
        _studio.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    private void KeepPicture()
    {
        Waiting taken = _waiting[0];
        _waiting.RemoveAt(0);
        _model!.QueueFree();
        _studio!.RemoveChild(_model);
        _model = null;
        if (_studio.GetTexture().GetImage() is { } image && !image.IsEmpty())
        {
            image.Convert(Image.Format.Rgba8);
            if (taken.Part.Form == PartForms.Server)
            {
                image = image.GetRegion(image.GetUsedRect());
            }

            image.GenerateMipmaps();
            taken.Picture.SetImage(image);
        }

        Finished[taken.Name] = taken.Picture;
    }

    private void BuildStudio()
    {
        _light ??= new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color("dfe6f2"), GroundBottomColor = new Color("4a4f58") } },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.55f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
        };
        _studio = new SubViewport
        {
            Size = Size,
            OwnWorld3D = true,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
        };
        _studio.AddChild(new WorldEnvironment { Environment = _light });
        _camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Near = 0.1f, Far = 4 };
        _studio.AddChild(_camera);
        _sun = new DirectionalLight3D();
        _studio.AddChild(_sun);
        AddChild(_studio);
    }

    /// <summary>Most parts from the side the player sees while installing. GPUs show their fans, RAM lies on its contacts, modules show their front.</summary>
    private static (Vector3 Direction, Vector3 Up) GetView(PartId part)
    {
        if (part.Form == PartForms.Server)
        {
            return (new Vector3(-0.04f, 0.07f, 1).Normalized(), Vector3.Up);
        }

        return part.Kind switch
        {
            PartKinds.Gpu => (new Vector3(-0.55f, -1, 0.35f).Normalized(), new Vector3(-1, 0.4f, 0)),
            PartKinds.Ram => (new Vector3(-0.45f, -0.25f, 1).Normalized(), Vector3.Left),
            _ => (new Vector3(-1, 0.35f, 0.55f).Normalized(), Vector3.Up),
        };
    }

    /// <summary>How high the picture has to be so that the whole box is on it.</summary>
    private static float MeasureHeight(Aabb box, Basis view)
    {
        Vector2 low = Vector2.Inf;
        Vector2 high = -Vector2.Inf;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 position = box.GetEndpoint(corner) - box.GetCenter();
            var flat = new Vector2(position.Dot(view.X), position.Dot(view.Y));
            low = low.Min(flat);
            high = high.Max(flat);
        }

        Vector2 extent = high - low;
        return Mathf.Max(extent.Y, extent.X * Size.Y / Size.X);
    }

    /// <param name="Path">Null if there is no model, then a simple shape takes its place.</param>
    private sealed record Waiting(string Name, PartId Part, string? Path, ImageTexture Picture);
}
