using Godot;

namespace TrainYourAI.Game;

/// <summary>
/// The lights of one server module or rack. The model gets its own copies of the glowing materials,
/// so others keep their light.
/// </summary>
public sealed class ServerLights
{
    private const string BusyName = "GlowBusy";

    private readonly List<Light> _lights = [];

    /// <param name="mayUse">Which names of materials belong to it, null for all that glow.</param>
    public ServerLights(Node3D model, Func<string, bool>? mayUse = null)
    {
        var copies = new Dictionary<string, BaseMaterial3D>();
        Collect(model, copies, mayUse);
        foreach ((string name, BaseMaterial3D copy) in copies)
        {
            int group = name.StartsWith(BusyName, StringComparison.Ordinal) ? name[^1] - '0' : 0;
            _lights.Add(new Light(copy, copy.EmissionEnergyMultiplier, copy.AlbedoColor, group));
        }
    }

    /// <param name="brightness">0 is off, 1 normal.</param>
    /// <param name="busy">0 to 1, how much the lights for activity flicker.</param>
    /// <param name="time">Seconds that run on, only needed if the module is busy.</param>
    public void Set(float brightness, float busy = 0, double time = 0)
    {
        foreach (Light light in _lights)
        {
            bool isOut = light.BusyGroup > 0 && busy > 0 && IsBlinkedOut(light.BusyGroup, busy, time);
            light.Set(isOut ? brightness * 0.06f : brightness);
        }
    }

    private static void Collect(Node node, Dictionary<string, BaseMaterial3D> copies, Func<string, bool>? mayUse)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } instance)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                string name = mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";
                if (!name.StartsWith("Glow", StringComparison.Ordinal) || mayUse?.Invoke(name) == false)
                {
                    continue;
                }

                if (!copies.TryGetValue(name, out BaseMaterial3D? copy))
                {
                    copy = (BaseMaterial3D)ServerMaterials.Get(name).Duplicate();
                    copies[name] = copy;
                }

                instance.SetSurfaceOverrideMaterial(surface, copy);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            Collect(child, copies, mayUse);
        }
    }

    /// <summary>Irregular flicker without a memory: every group of lights has its own steps.</summary>
    private static bool IsBlinkedOut(int group, float busy, double time)
    {
        long step = (long)(time * (7 + 3 * group));
        uint mixed = (uint)(step * 2654435761 + group * 40503) ^ 0x5bd1e995;
        mixed ^= mixed >> 13;
        mixed *= 1274126177;
        return (mixed >> 8) % 100 < busy * 65;
    }

    private sealed class Light(BaseMaterial3D material, float energy, Color color, int busyGroup)
    {
        private float _shown = -1;

        public int BusyGroup { get; } = busyGroup;

        public void Set(float brightness)
        {
            if (Mathf.Abs(brightness - _shown) < 0.004f)
            {
                return;
            }

            _shown = brightness;
            material.EmissionEnergyMultiplier = energy * brightness;
            // The colour goes down as well, otherwise a lamp that is off would still look coloured.
            material.AlbedoColor = color * Mathf.Lerp(0.18f, 1, Mathf.Min(1, brightness));
        }
    }
}
