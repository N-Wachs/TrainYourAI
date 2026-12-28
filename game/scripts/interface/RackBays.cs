using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>The bays of a rack from top to bottom: the free ones, then the fixed ones for power and network.</summary>
public static class RackBays
{
    public const int Power = Pc.BayCount;
    public const int Network = Pc.BayCount + 1;
    public const int Count = Pc.BayCount + 2;

    public static PartId? GetModule(Pc server, int bay) =>
        bay < Pc.BayCount ? server.Bays[bay] : server.Parts.GetValueOrDefault(bay == Power ? PartKinds.Psu : PartKinds.Network);

    /// <summary>
    /// Where the next module of this kind goes: into the first free bay, otherwise it replaces the weakest one of its kind.
    /// -1 if the rack is full without one.
    /// </summary>
    public static int FindTarget(Pc server, string kind)
    {
        if (kind is PartKinds.Psu or PartKinds.Network)
        {
            return kind == PartKinds.Psu ? Power : Network;
        }

        int free = server.Bays.IndexOf(null);
        return free >= 0 || server.GetParts(kind).MinBy(module => module.Tier) is not { } weakest ? free : server.Bays.IndexOf(weakest);
    }
}
