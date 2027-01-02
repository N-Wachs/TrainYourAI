using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Texts;

namespace TrainYourAI.Simulation;

/// <summary>
/// What a part would do in a machine: where it goes, what it replaces and what it needs. Only advice for the player, so it is
/// stricter than what <see cref="Install"/> allows, and it counts weak GPUs that <see cref="IsImprovement"/> leaves out.
/// </summary>
public sealed partial class Game
{
    /// <summary>The first empty bay, otherwise the one with the weakest module of this kind, -1 if there is none.</summary>
    /// <param name="kind">One of <see cref="PartKinds.Modules"/>, power and network have a place of their own.</param>
    public static int FindBay(Pc pc, string kind)
    {
        int empty = pc.Bays.IndexOf(null);
        return empty >= 0 || !pc.GetParts(kind).Any() ? empty : pc.Bays.IndexOf(pc.GetParts(kind).MinBy(module => module.Tier));
    }

    /// <summary>
    /// The slot or bay in which a part would be better than now: a free one, or the one with the weakest part of a lower tier.
    /// -1 if there is only one place for it, null if it would not help.
    /// </summary>
    public int? FindUsefulSlot(Pc pc, PartId part)
    {
        if (pc.IsServer && PartKinds.Modules.Contains(part.Kind))
        {
            int bay = FindBay(pc, part.Kind);
            return bay >= 0 && (pc.Bays[bay] is not { } module || module.Tier < part.Tier) ? bay : null;
        }

        if (part.Kind != PartKinds.Gpu)
        {
            return !pc.Parts.TryGetValue(part.Kind, out PartId? old) || old.Tier < part.Tier ? -1 : null;
        }

        if (FindGpuSlot(pc) is var free and >= 0)
        {
            return free;
        }

        int count = CountGpuSlots(pc);
        if (count == 0)
        {
            return null;
        }

        int weakest = Enumerable.Range(0, count).MinBy(slot => pc.Gpus[slot]!.Tier);
        return pc.Gpus[weakest]!.Tier < part.Tier ? weakest : null;
    }

    /// <summary>Right after a part was installed: true if there is another one just like it and a free place for it.</summary>
    public bool CanInstallAnother(Pc pc, PartId part)
    {
        // For a guest the part only leaves the inventory with the next update.
        int onTheWay = IsCopy ? 1 : 0;
        int free = pc.IsServer
            ? PartKinds.Modules.Contains(part.Kind) ? pc.Bays.Count(bay => bay == null) : 0
            : part.Kind == PartKinds.Gpu ? pc.Gpus.Take(CountGpuSlots(pc)).Count(gpu => gpu == null) : 0;
        return free > onTheWay && State.Inventory.Count(other => other == part) > onTheWay;
    }

    /// <summary>What a new part of this kind would replace in this machine, null if it only fills a gap or if there is no place for it.</summary>
    public PartId? FindReplaced(Pc pc, string kind)
    {
        if (pc.IsServer && PartKinds.Modules.Contains(kind))
        {
            return FindBay(pc, kind) is var bay and >= 0 ? pc.Bays[bay] : null;
        }

        return pc.IsServer || kind != PartKinds.Gpu ? pc.Parts.GetValueOrDefault(kind)
            : HasGap(pc, PartKinds.Gpu) ? null : pc.Gpus.OfType<PartId>().MinBy(gpu => gpu.Tier);
    }

    /// <summary>What speaks against buying a part for this machine: no place, or too little power. Null if it can be used at once.</summary>
    public string? GetBuyWarning(PartId part, Pc pc)
    {
        if (pc.IsServer && PartKinds.Modules.Contains(part.Kind) && !State.Pcs.Exists(other => other.IsServer && FindBay(other, part.Kind) >= 0))
        {
            return "No rack has a bay for it";
        }

        if (part.Kind == PartKinds.Gpu && !pc.IsServer && !pc.Parts.ContainsKey(PartKinds.Board))
        {
            return "Needs a motherboard first";
        }

        PartInfo info = Parts.Get(part);
        double now = GetPcWatts(pc);
        if (part.Kind == PartKinds.Psu)
        {
            return info.Provides < now ? $"{GetMachineName(pc)} needs {NumberTexts.Watts(now)}" : null;
        }

        double added = info.Watts - (FindReplaced(pc, part.Kind) is { } old ? Parts.Get(old).Watts : 0);
        if (added > 0 && pc.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) && now + added > Parts.Get(psu).Provides)
        {
            return $"{Data.GetKind(PartKinds.Psu, pc.Form).Name} too weak for {NumberTexts.Watts(now + added)}";
        }

        // Also the machines that are switched off, because the player wants to use them all.
        double all = State.Pcs.Sum(GetPcWatts) + added;
        if (added > 0 && all > FuseWatts)
        {
            return $"Fuse too small for {NumberTexts.Watts(all)}";
        }

        return part.Kind == PartKinds.Board && pc.Parts.TryGetValue(PartKinds.Case, out PartId? pcCase) && info.Slots > Parts.Get(pcCase).Fits
            ? $"The case has only room for {Parts.Get(pcCase).Fits} GPUs" : null;
    }
}
