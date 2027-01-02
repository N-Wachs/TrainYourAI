using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;

namespace TrainYourAI.Simulation;

public sealed partial class Game
{
    /// <summary>PCs that are complete, switched on and have power.</summary>
    public IReadOnlyList<Pc> RunningPcs => State.IsFuseTripped ? [] : [.. State.Pcs.Where(pc => pc.IsOn && pc.IsComplete)];

    public GarageLevel Fuse => GetLevel(Balance.Fuses, State.FuseLevel);

    public GarageLevel Cooling => GetLevel(Balance.Coolings, State.CoolingLevel);

    public double FuseWatts => Fuse.Watts;

    public double CoolingWatts => Cooling.Watts;

    public double UsedWatts => RunningPcs.Sum(GetPcWatts);

    /// <summary>1 while the cooling is strong enough, down to 0.5 when it is far too hot.</summary>
    public double HeatFactor => Math.Clamp(CoolingWatts / Math.Max(1, GetHeat()), 0.5, 1);

    public double Temperature => 19 + 13 * Math.Min(1.6, GetHeat() / CoolingWatts);

    /// <summary>All parts together. A good power supply loses less.</summary>
    public double GetPcWatts(Pc pc) => Math.Round(
        pc.AllParts.Sum(part => Parts.Get(part).Watts) * (pc.Parts.TryGetValue(PartKinds.Psu, out PartId? psu) ? Parts.Get(psu).Brand.Watts : 1));

    /// <summary>VRAM in parameters.</summary>
    public double GetVram(IEnumerable<Pc> pcs) => GetMemory(pcs, PartKinds.Gpu);

    public double GetRam(IEnumerable<Pc> pcs) => GetMemory(pcs, PartKinds.Ram);

    /// <summary>Storage of all SSDs, also of PCs that are switched off.</summary>
    public double StorageTotal => GetMemory(State.Pcs, PartKinds.Ssd);

    public double StorageUsed => State.Models.Sum(model => model.Parameters) + (State.Run?.Parameters ?? 0) + (State.FinishedModel?.Parameters ?? 0);

    public double StorageFree => StorageTotal - StorageUsed;

    private double GetMemory(IEnumerable<Pc> pcs, string kind) => pcs.SelectMany(pc => pc.GetParts(kind)).Sum(part => Parts.Get(part).Memory);

    /// <summary>How many GPUs fit, limited by the board and the case. A server has bays instead.</summary>
    public int CountGpuSlots(Pc pc)
    {
        if (pc.IsServer)
        {
            return 0;
        }

        int slots = pc.Parts.TryGetValue(PartKinds.Board, out PartId? board) ? Parts.Get(board).Slots : 1;
        int fits = pc.Parts.TryGetValue(PartKinds.Case, out PartId? pcCase) ? Parts.Get(pcCase).Fits : 1;
        return Math.Min(slots, fits);
    }

    // ---------- shop ----------

    /// <summary>
    /// The highest tier the shop offers. Memory parts follow the biggest model, power supplies follow the GPUs,
    /// the others are all visible.
    /// </summary>
    public int GetHighestTier(string kind, string form = PartForms.Pc)
    {
        if (Parts.CountTiers(kind, form) is var count and not int.MaxValue)
        {
            return count - 1;
        }

        int tier = kind == PartKinds.Psu ? Data.GetKind(kind, form).Tiers.Count - 1 : 1;
        while (State.BestParameters >= GetUnlockSize(new PartId(kind, tier + 1, 0, form)))
        {
            tier++;
        }

        return tier;
    }

    /// <summary>
    /// The tiers the shop shows, from low to high. It looks at all machines of this form together, so every one of them can get the
    /// next tier and can catch up with the others. Besides there are always the newest tiers, and the next one that is still locked.
    /// </summary>
    public IReadOnlyList<int> GetOfferedTiers(string kind, string form = PartForms.Pc)
    {
        const int newest = 3;
        int highest = GetHighestTier(kind, form);
        List<Pc> machines = State.Pcs.FindAll(pc => pc.Form == form);
        List<int> installed = [.. machines.SelectMany(pc => pc.GetParts(kind)).Select(part => part.Tier).Distinct()];
        bool hasGap = installed.Count == 0 || machines.Exists(pc => HasGap(pc, kind));
        int lowest = hasGap ? 0 : installed.Min() + 1;
        if (Parts.CountTiers(kind, form) != int.MaxValue)
        {
            return [.. Enumerable.Range(0, highest + 1).Where(tier => tier >= lowest)];
        }

        return [.. installed.Concat(installed.Select(tier => tier + 1))
            .Concat(Enumerable.Range(highest - newest + 1, newest + 1))
            .Where(tier => tier >= lowest && tier <= highest + 1)
            .Distinct()
            .Order()];
    }

    /// <summary>True if a part of this kind fits in without replacing another one.</summary>
    public bool HasGap(Pc pc, string kind) =>
        pc.IsServer && PartKinds.Modules.Contains(kind) ? pc.Bays.Contains(null)
        : kind == PartKinds.Gpu ? FindGpuSlot(pc) >= 0
        : !pc.Parts.ContainsKey(kind);

    /// <summary>The model the player needs first, before the shop offers this part. 0 if it is offered from the start.</summary>
    public double GetUnlockSize(PartId part)
    {
        PartKind kind = Data.GetKind(part.Kind, part.Form);
        if (kind.Growth == null || part.Tier <= 1 || (part.Kind == PartKinds.Psu && part.Tier < kind.Tiers.Count))
        {
            return 0;
        }

        if (part.Kind is PartKinds.Cpu or PartKinds.Network)
        {
            return GetUnlockSize(part with { Kind = PartKinds.Gpu });
        }

        PartInfo before = Parts.Get(part with { Tier = part.Tier - 1, Brand = 0 });
        if (part.Kind == PartKinds.Psu)
        {
            // As soon as there are GPUs the one before is too weak for. So power never blocks an upgrade for good.
            int gpuTier = 0;
            while (GetMostWatts(gpuTier, part.Form) <= before.Provides)
            {
                gpuTier++;
            }

            return GetUnlockSize(new PartId(PartKinds.Gpu, gpuTier, 0, part.Form));
        }

        // An SSD holds several models, so its tiers have more memory than the GPUs of the same time.
        double factor = kind.Id == PartKinds.Gpu ? 1 : kind.Tiers[0].Memory / Data.GetKind(PartKinds.Gpu, part.Form).Tiers[0].Memory;
        return before.Memory / factor * 0.75;
    }

    public bool Buy(PartId part)
    {
        PartInfo info = Parts.Get(part);
        return part.Tier <= GetHighestTier(part.Kind, part.Form) && Pay(info.Price, info.Name, new BuyPart(part))
            && AddOrder(new Order { Name = info.Name, Part = part }, Balance.DeliverySeconds);
    }

    /// <summary>All datasets the player can buy now or already owns, also the endless ones of every kind.</summary>
    public IReadOnlyList<Dataset> GetOfferedDatasets() => Data.GetUnlockedDatasets(State.BestParameters);

    public bool OwnsDataset(string id) => State.DatasetIds.Contains(id);

    public bool BuyDataset(string id)
    {
        Dataset dataset = Data.GetDataset(id);
        if (OwnsDataset(id) || State.Orders.Any(order => order.DatasetId == id) || State.BestParameters < dataset.UnlockedFrom)
        {
            return false;
        }

        return Pay(dataset.Price, dataset.Name, new BuyDataset(id)) && AddOrder(new Order { Name = dataset.Name, DatasetId = id }, Balance.DownloadSeconds);
    }

    /// <summary>There is always a next one.</summary>
    public GarageLevel? NextFuse => GetLevel(Balance.Fuses, State.FuseLevel + 1);

    /// <summary>There is always a next one.</summary>
    public GarageLevel? NextCooling => GetLevel(Balance.Coolings, State.CoolingLevel + 1);

    public bool BuyFuse() => BuyUpgrade(NextFuse, Order.Fuse, new BuyFuse(State.FuseLevel));

    public bool BuyCooling() => BuyUpgrade(NextCooling, Order.Cooling, new BuyCooling(State.CoolingLevel));

    /// <summary>The next place for a PC in this garage, null if it is full.</summary>
    public PcPlace? NextPlace =>
        CountMachines(PartForms.Pc) is var count && count < Garage.PcPlaces && count - 1 < Balance.Places.Count ? Balance.Places[count - 1] : null;

    public bool CanBuyPlace => NextPlace is { } place && State.BestParameters >= place.UnlockedFrom && State.Money >= place.Price;

    public bool BuyPlace()
    {
        if (!CanBuyPlace || !Pay(NextPlace!.Price, "Place for another PC", new BuyPlace(State.Pcs.Count)))
        {
            return false;
        }

        if (IsCopy)
        {
            return true;
        }

        State.Pcs.Add(new Pc());
        return true;
    }

    // ---------- packages and installing ----------

    /// <summary>Opens the package at the hatch.</summary>
    public void Unpack()
    {
        if (Send(new Unpack()))
        {
            return;
        }

        State.Inventory.AddRange(State.Package);
        State.Package.Clear();
    }

    /// <summary>Why a part cannot be installed, null if it can.</summary>
    public string? GetInstallProblem(Pc pc, PartId part)
    {
        if (part.Form != pc.Form)
        {
            return part.Form == PartForms.Server ? "Server parts only fit into a server" : "This part only fits into a PC";
        }

        if (pc.IsOn)
        {
            return pc.IsServer ? "Switch the server off first" : "Switch the PC off first";
        }

        if (pc.IsServer)
        {
            return PartKinds.Modules.Contains(part.Kind) && FindBay(pc, part.Kind) < 0 ? "All bays are full" : null;
        }

        if (part.Kind == PartKinds.Case)
        {
            int gpuCount = pc.Gpus.Count(gpu => gpu != null);
            return gpuCount > Parts.Get(part).Fits ? "Too small for the GPUs in this PC" : null;
        }

        if (!pc.Parts.ContainsKey(PartKinds.Case))
        {
            return "Needs a case first";
        }

        if (part.Kind is PartKinds.Cpu or PartKinds.Cooler or PartKinds.Ram or PartKinds.Gpu && !pc.Parts.ContainsKey(PartKinds.Board))
        {
            return "Needs a motherboard first";
        }

        if (part.Kind == PartKinds.Cooler && !pc.Parts.ContainsKey(PartKinds.Cpu))
        {
            return "Needs a CPU first";
        }

        if (part.Kind == PartKinds.Board && pc.Gpus.Count(gpu => gpu != null) > Parts.Get(part).Slots)
        {
            return "Too few slots for the GPUs in this PC";
        }

        if (part.Kind == PartKinds.Gpu && FindGpuSlot(pc) < 0 && CountGpuSlots(pc) == 0)
        {
            return "No slot for a GPU";
        }

        return null;
    }

    /// <summary>Puts a part into a PC. A part that was in this place goes back to the inventory.</summary>
    /// <param name="gpuSlot">Only for GPUs: which slot, or -1 for the first free one (the weakest is replaced if none is free).
    /// For all modules of a server: which bay.</param>
    public bool Install(Pc pc, PartId part, int gpuSlot = -1)
    {
        if (!State.Inventory.Contains(part) || GetInstallProblem(pc, part) != null)
        {
            return false;
        }

        if (Send(new InstallPart(State.Pcs.IndexOf(pc), part, gpuSlot, FindPart(pc, part.Kind, gpuSlot))))
        {
            return true;
        }

        PartId? old;
        if (pc.IsServer && PartKinds.Modules.Contains(part.Kind))
        {
            int bay = gpuSlot >= 0 && gpuSlot < pc.Bays.Count ? gpuSlot : FindBay(pc, part.Kind);
            old = pc.Bays[bay];
            pc.Bays[bay] = part;
        }
        else if (part.Kind == PartKinds.Gpu)
        {
            int slot = gpuSlot >= 0 && gpuSlot < CountGpuSlots(pc) ? gpuSlot : FindGpuSlot(pc);
            if (slot < 0)
            {
                slot = Enumerable.Range(0, CountGpuSlots(pc)).MinBy(index => pc.Gpus[index]!.Tier);
            }

            old = pc.Gpus[slot];
            pc.Gpus[slot] = part;
        }
        else
        {
            old = pc.Parts.GetValueOrDefault(part.Kind);
            pc.Parts[part.Kind] = part;
        }

        State.Inventory.Remove(part);
        if (old != null)
        {
            State.Inventory.Add(old);
        }

        return true;
    }

    /// <param name="gpuSlot">Which GPU, or which bay of a server.</param>
    public bool Remove(Pc pc, string kind, int gpuSlot = 0)
    {
        if (pc.IsServer && PartKinds.Modules.Contains(kind))
        {
            if (pc.IsOn || pc.Bays[gpuSlot] is not { } module || module.Kind != kind)
            {
                return false;
            }

            if (Send(new RemovePart(State.Pcs.IndexOf(pc), gpuSlot, module)))
            {
                return true;
            }

            pc.Bays[gpuSlot] = null;
            State.Inventory.Add(module);
            return true;
        }

        PartId? part = kind == PartKinds.Gpu ? pc.Gpus[gpuSlot] : pc.Parts.GetValueOrDefault(kind);
        bool isNeeded = kind == PartKinds.Case && pc.AllParts.Count() > 1
            || kind == PartKinds.Board && (pc.Gpus.Any(gpu => gpu != null) || pc.Parts.ContainsKey(PartKinds.Cpu) || pc.Parts.ContainsKey(PartKinds.Ram))
            || kind == PartKinds.Cpu && pc.Parts.ContainsKey(PartKinds.Cooler);
        if (part == null || pc.IsOn || isNeeded)
        {
            return false;
        }

        if (Send(new RemovePart(State.Pcs.IndexOf(pc), gpuSlot, part)))
        {
            return true;
        }

        if (kind == PartKinds.Gpu)
        {
            pc.Gpus[gpuSlot] = null;
        }
        else
        {
            pc.Parts.Remove(kind);
        }

        State.Inventory.Add(part);
        return true;
    }

    /// <summary>True if the part fills a gap in the PC or is of a higher tier than a part in it. Used for the goal text.</summary>
    public bool IsImprovement(Pc pc, PartId part)
    {
        if (part.Form != pc.Form)
        {
            return false;
        }

        if (pc.IsServer && PartKinds.Modules.Contains(part.Kind))
        {
            return pc.Bays.Contains(null) || pc.GetParts(part.Kind).Any(module => module.Tier < part.Tier);
        }

        if (part.Kind != PartKinds.Gpu)
        {
            return !pc.Parts.TryGetValue(part.Kind, out PartId? installed) || installed.Tier < part.Tier;
        }

        // An old GPU in a free slot helps a little, but it is not worth a goal beside much better ones.
        List<PartId> gpus = [.. pc.Gpus.OfType<PartId>()];
        return gpus.Any(gpu => gpu.Tier < part.Tier) || (FindGpuSlot(pc) >= 0 && gpus.All(gpu => gpu.Tier <= part.Tier + 1));
    }

    public double GetSellPrice(PartId part) => Parts.Get(part).Price * Balance.SellShare;

    public bool Sell(PartId part)
    {
        if (!State.Inventory.Contains(part))
        {
            return false;
        }

        if (Send(new SellPart(part)))
        {
            return true;
        }

        State.Inventory.Remove(part);
        State.Money += GetSellPrice(part);
        return true;
    }

    // ---------- power ----------

    /// <summary>Why a PC cannot be switched on, null if it can.</summary>
    public string? GetPowerProblem(Pc pc)
    {
        if (!pc.IsComplete)
        {
            return "Missing: " + string.Join(", ", pc.MissingKinds.Select(kind => Data.GetKind(kind, pc.Form).Name));
        }

        double provides = Parts.Get(pc.Parts[PartKinds.Psu]).Provides;
        if (GetPcWatts(pc) > provides)
        {
            return $"The power supply is too weak, it needs {GetPcWatts(pc):0} W";
        }

        return State.IsFuseTripped ? "No power, the fuse has tripped" : null;
    }

    /// <summary>Numbers of the machines on which a player works right now. Only set in a lobby, and never saved.</summary>
    public IReadOnlySet<int> OpenMachines { get; set; } = new HashSet<int>();

    public bool SwitchPc(Pc pc, bool isOn)
    {
        if (isOn && (GetPowerProblem(pc) != null || OpenMachines.Contains(State.Pcs.IndexOf(pc))))
        {
            return false;
        }

        if (Send(new SwitchPc(State.Pcs.IndexOf(pc), isOn)))
        {
            return true;
        }

        pc.IsOn = isOn;
        return true;
    }

    /// <summary>Flips the switch at the fuse box. If the PCs still need too much, the last ones stay off.</summary>
    public void ResetFuse()
    {
        if (Send(new ResetFuse()))
        {
            return;
        }

        State.IsFuseTripped = false;
        for (int index = State.Pcs.Count - 1; index >= 0 && UsedWatts > FuseWatts; index--)
        {
            State.Pcs[index].IsOn = false;
        }
    }

    private void StepPower()
    {
        if (!State.IsFuseTripped && UsedWatts > FuseWatts)
        {
            State.IsFuseTripped = true;
            Report(GameEventType.FuseTripped, "The fuse has tripped");
        }
    }

    private void StepOrders(double seconds)
    {
        foreach (Order order in State.Orders)
        {
            order.SecondsLeft -= seconds;
        }

        Order[] arrived = [.. State.Orders.Where(order => order.SecondsLeft <= 0)];
        State.Orders.RemoveAll(order => order.SecondsLeft <= 0);
        foreach (Order order in arrived)
        {
            if (order.Part != null)
            {
                State.Package.Add(order.Part);
                Report(GameEventType.PackageArrived, order.Name);
            }
            else if (order.DatasetId != null)
            {
                State.DatasetIds.Add(order.DatasetId);
                Report(GameEventType.DownloadFinished, order.Name);
            }
            else
            {
                switch (order.Upgrade)
                {
                    case Order.Fuse:
                        State.FuseLevel++;
                        break;
                    case Order.Cooling:
                        State.CoolingLevel++;
                        break;
                    default:
                        throw new InvalidOperationException($"unknown order {order.Name}");
                }

                Report(GameEventType.UpgradeInstalled, order.Name);
            }
        }
    }

    private double GetHeat() => RunningPcs.Sum(pc =>
        GetPcWatts(pc) * (1 - pc.AllParts.Where(part => part.Kind is PartKinds.Cooler or PartKinds.Case || part.Form == PartForms.Server).Sum(part => Parts.Get(part).Cools) / 100));

    /// <summary>After the end of the list the last level grows on and on.</summary>
    private static GarageLevel GetLevel(List<GarageLevel> levels, int index)
    {
        if (index < levels.Count)
        {
            return levels[index];
        }

        GarageLevel last = levels[^1];
        int steps = index - levels.Count + 1;
        return new GarageLevel(
            $"{last.Name} {steps + 1}", PartCatalog.RoundWatts(last.Watts * Math.Pow(last.NextWatts, steps)),
            PartCatalog.RoundPrice(last.Price * Math.Pow(last.NextPrice, steps)));
    }

    /// <summary>What a full machine needs with GPUs of this tier and the hungriest brands.</summary>
    private double GetMostWatts(int gpuTier, string form)
    {
        double GetWatts(string kind, int tier) =>
            Enumerable.Range(0, Data.GetKind(kind, form).Brands.Count).Max(brand => Parts.Get(new PartId(kind, tier, brand, form)).Watts);
        if (form == PartForms.Server)
        {
            return Pc.BayCount * GetWatts(PartKinds.Gpu, gpuTier) + GetWatts(PartKinds.Network, gpuTier);
        }

        int slots = Data.GetKind(PartKinds.Board, form).Tiers.Max(board => board.Slots);
        return slots * GetWatts(PartKinds.Gpu, gpuTier) + GetWatts(PartKinds.Cpu, Data.GetKind(PartKinds.Cpu, form).Tiers.Count - 1);
    }

    /// <summary>What is installed in this place, null if it is empty, does not exist or is not chosen yet.</summary>
    private static PartId? FindPart(Pc pc, string kind, int slot)
    {
        if (pc.IsServer ? PartKinds.Modules.Contains(kind) : kind == PartKinds.Gpu)
        {
            return (pc.IsServer ? pc.Bays : pc.Gpus).ElementAtOrDefault(slot);
        }

        return pc.Parts.GetValueOrDefault(kind);
    }

    /// <summary>The first empty bay, otherwise the one with the weakest module of this kind, -1 if there is none.</summary>
    private static int FindBay(Pc pc, string kind)
    {
        int empty = pc.Bays.IndexOf(null);
        return empty >= 0 || !pc.GetParts(kind).Any() ? empty : pc.Bays.IndexOf(pc.GetParts(kind).MinBy(module => module.Tier));
    }

    private int FindGpuSlot(Pc pc) => Enumerable.Range(0, CountGpuSlots(pc)).Where(index => pc.Gpus[index] == null).DefaultIfEmpty(-1).First();

    private bool BuyUpgrade(GarageLevel? level, string upgrade, GameCommand command)
    {
        return level != null && State.Orders.All(order => order.Upgrade != upgrade) && Pay(level.Price, level.Name, command)
            && AddOrder(new Order { Name = level.Name, Upgrade = upgrade }, Balance.DeliverySeconds);
    }

    private bool AddOrder(Order order, double seconds)
    {
        if (IsCopy)
        {
            return true;
        }

        order.Id = NextId();
        order.SecondsLeft = order.SecondsTotal = seconds;
        State.Orders.Add(order);
        return true;
    }

    /// <param name="command">What is bought. A copy only sends it to the host, who then takes the money.</param>
    private bool Pay(double price, string name, GameCommand command)
    {
        if (State.Money < price)
        {
            return false;
        }

        if (Send(command))
        {
            return true;
        }

        State.Money -= price;
        Report(GameEventType.Purchase, name, price);
        return true;
    }
}
