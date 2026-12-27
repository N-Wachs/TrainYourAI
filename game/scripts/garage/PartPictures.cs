using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game.Garage;

/// <summary>Takes one picture of every part model for the cards of the installation view.</summary>
public partial class PartPictures : Node
{
    private static readonly Vector2I Size = new(320, 220);

    private readonly Dictionary<string, SubViewport> _pictures = [];

    public Texture2D Get(PartId part)
    {
        string name = PartModels.GetFileName(part);
        if (!_pictures.TryGetValue(name, out SubViewport? viewport))
        {
            viewport = CreatePicture(part);
            AddChild(viewport);
            _pictures[name] = viewport;
        }

        return viewport.GetTexture();
    }

    private static SubViewport CreatePicture(PartId part)
    {
        var viewport = new SubViewport
        {
            Size = Size,
            OwnWorld3D = true,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        viewport.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Colors.Black,
                Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color("dfe6f2"), GroundBottomColor = new Color("4a4f58") } },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightEnergy = 0.55f,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            },
        });
        Node3D model = PartModels.CreatePart(part);
        viewport.AddChild(model);
        Aabb box = PartView.MeasureBox(model);

        // Every part from the side the player sees while installing, only GPUs show their fans.
        bool isGpu = part.Kind == PartKinds.Gpu;
        Vector3 direction = (isGpu ? new Vector3(-0.55f, -1, 0.35f) : new Vector3(-1, 0.35f, 0.55f)).Normalized();
        Vector3 up = isGpu ? new Vector3(-1, 0.4f, 0) : Vector3.Up;
        var camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Position = box.GetCenter() + direction * 2,
            Near = 0.1f,
            Far = 4,
        };
        camera.Basis = Basis.LookingAt(-direction, up);
        camera.Size = MeasureHeight(box, camera.Basis) * 1.08f;
        viewport.AddChild(camera);
        viewport.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-(direction + camera.Basis.Y * 0.8f - camera.Basis.X * 0.7f).Normalized(), up), LightEnergy = 1.3f });
        return viewport;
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
}
