using TrainYourAI.Simulation.Data;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Simulation;

public sealed partial class Game
{
    /// <summary>PCs that are complete, switched on and have power.</summary>
    public IReadOnlyList<Pc> RunningPcs => State.IsFuseTripped ? [] : [.. State.Pcs.Where(pc => pc.IsOn && pc.IsComplete)];

    public double FuseWatts => Balance.Fuses[State.FuseLevel].Watts;

    public double CoolingWatts => Balance.Coolings[State.CoolingLevel].Watts;

    public double UsedWatts => RunningPcs.Sum(GetPcWatts);

    /// <summary>1 while the cooling is strong enough, down to 0.5 when it is far too hot.</summary>
    public double HeatFactor => Math.Clamp(CoolingWatts / Math.Max(1, GetHeat()), 0.5, 1);

    public double Temperature => 19 + 13 * Math.Min(1.6, GetHeat() / CoolingWatts);

    public double GetPcWatts(Pc pc) => pc.AllParts.Sum(part => Parts.Get(part).Watts);

    /// <summary>VRAM in parameters.</summary>
    public double GetVram(IEnumerable<Pc> pcs) => pcs.SelectMany(pc => pc.Gpus).OfType<PartId>().Sum(gpu => Parts.Get(gpu).Memory);

    public double GetRam(IEnumerable<Pc> pcs) => pcs.Where(pc => pc.Parts.ContainsKey(PartKinds.Ram)).Sum(pc => Parts.Get(pc.Parts[PartKinds.Ram]).Memory);

    /// <summary>Storage of all SSDs, also of PCs that are switched off.</summary>
    public double StorageTotal => State.Pcs.Where(pc => pc.Parts.ContainsKey(PartKinds.Ssd)).Sum(pc => Parts.Get(pc.Parts[PartKinds.Ssd]).Memory);

    public double StorageUsed => State.Models.Sum(model => model.Parameters) + (State.Run?.Parameters ?? 0) + (State.FinishedModel?.Parameters ?? 0);

    public double StorageFree => StorageTotal - StorageUsed;

    /// <summary>How many GPUs fit, limited by the board and the case.</summary>
    public int CountGpuSlots(Pc pc)
    {
        int slots = pc.Parts.TryGetValue(PartKinds.Board, out PartId? board) ? Parts.Get(board).Slots : 1;
        int fits = pc.Parts.TryGetValue(PartKinds.Case, out PartId? pcCase) ? Parts.Get(pcCase).Fits : 1;
        return Math.Min(slots, fits);
    }

    // ---------- shop ----------

    /// <summary>The highest tier the shop offers. Memory parts follow the biggest model, the others are all visible.</summary>
    public int GetHighestTier(string kind)
    {
        if (Parts.CountTiers(kind) is var count and not int.MaxValue)
        {
            return count - 1;
        }

        int tier = 1;
        double factor = kind == PartKinds.Ssd ? 6 : 1;
        while (State.BestParameters >= Parts.Get(new PartId(kind, tier, 0)).Memory / factor * 0.75)
        {
            tier++;
        }

        return tier;
    }

    public bool Buy(PartId part)
    {
        PartInfo info = Parts.Get(part);
        return part.Tier <= GetHighestTier(part.Kind) && Pay(info.Price, info.Name)
            && AddOrder(new Order { Name = info.Name, Part = part }, Balance.DeliverySeconds);
    }

    /// <summary>All datasets the player can see: owned, for sale and always one future one.</summary>
    public IReadOnlyList<Dataset> GetOfferedDatasets()
    {
        var offered = Balance.Datasets.Where(dataset => State.BestParameters >= dataset.UnlockedFrom).ToList();
        for (int index = 0; State.BestParameters >= Data.GetDataset(GameData.FutureId + index).UnlockedFrom; index++)
        {
            offered.Add(Data.GetDataset(GameData.FutureId + index));
        }

        return offered;
    }

    public bool OwnsDataset(string id) => State.DatasetIds.Contains(id);

    public bool BuyDataset(string id)
    {
        Dataset dataset = Data.GetDataset(id);
        if (OwnsDataset(id) || State.Orders.Any(order => order.DatasetId == id) || State.BestParameters < dataset.UnlockedFrom)
        {
            return false;
        }

        return Pay(dataset.Price, dataset.Name) && AddOrder(new Order { Name = dataset.Name, DatasetId = id }, Balance.DownloadSeconds);
    }

    public GarageLevel? NextFuse => State.FuseLevel + 1 < Balance.Fuses.Count ? Balance.Fuses[State.FuseLevel + 1] : null;

    public GarageLevel? NextCooling => State.CoolingLevel + 1 < Balance.Coolings.Count ? Balance.Coolings[State.CoolingLevel + 1] : null;

    public bool BuyFuse() => BuyUpgrade(NextFuse, "fuse");

    public bool BuyCooling() => BuyUpgrade(NextCooling, "cooling");

    public PcPlace? NextPlace => State.Pcs.Count - 1 < Balance.Places.Count ? Balance.Places[State.Pcs.Count - 1] : null;

    public bool CanBuyPlace => NextPlace is { } place && State.BestParameters >= place.UnlockedFrom && State.Money >= place.Price;

    public bool BuyPlace()
    {
        if (!CanBuyPlace || !Pay(NextPlace!.Price, "Place for another PC"))
        {
            return false;
        }

        State.Pcs.Add(new Pc());
        return true;
    }

    // ---------- packages and installing ----------

    /// <summary>Opens the package at the hatch.</summary>
    public void Unpack()
    {
        State.Inventory.AddRange(State.Package);
        State.Package.Clear();
    }

    /// <summary>Why a part cannot be installed, null if it can.</summary>
    public string? GetInstallProblem(Pc pc, PartId part)
    {
        if (pc.IsOn)
        {
            return "Switch the PC off first";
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
    /// <param name="gpuSlot">Only for GPUs: which slot, or -1 for the first free one (the weakest is replaced if none is free).</param>
    public bool Install(Pc pc, PartId part, int gpuSlot = -1)
    {
        if (!State.Inventory.Contains(part) || GetInstallProblem(pc, part) != null)
        {
            return false;
        }

        PartId? old;
        if (part.Kind == PartKinds.Gpu)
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

    public bool Remove(Pc pc, string kind, int gpuSlot = 0)
    {
        PartId? part = kind == PartKinds.Gpu ? pc.Gpus[gpuSlot] : pc.Parts.GetValueOrDefault(kind);
        bool isNeeded = kind == PartKinds.Case && pc.AllParts.Count() > 1
            || kind == PartKinds.Board && (pc.Gpus.Any(gpu => gpu != null) || pc.Parts.ContainsKey(PartKinds.Cpu) || pc.Parts.ContainsKey(PartKinds.Ram))
            || kind == PartKinds.Cpu && pc.Parts.ContainsKey(PartKinds.Cooler);
        if (part == null || pc.IsOn || isNeeded)
        {
            return false;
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
        if (!State.Inventory.Remove(part))
        {
            return false;
        }

        State.Money += GetSellPrice(part);
        return true;
    }

    // ---------- power ----------

    /// <summary>Why a PC cannot be switched on, null if it can.</summary>
    public string? GetPowerProblem(Pc pc)
    {
        if (!pc.IsComplete)
        {
            return "Missing: " + string.Join(", ", pc.MissingKinds.Select(kind => Data.GetKind(kind).Name));
        }

        double provides = Parts.Get(pc.Parts[PartKinds.Psu]).Provides;
        if (GetPcWatts(pc) > provides)
        {
            return $"The power supply is too weak, it needs {GetPcWatts(pc):0} W";
        }

        return State.IsFuseTripped ? "No power, the fuse has tripped" : null;
    }

    public bool SwitchPc(Pc pc, bool isOn)
    {
        if (isOn && GetPowerProblem(pc) != null)
        {
            return false;
        }

        pc.IsOn = isOn;
        return true;
    }

    /// <summary>Flips the switch at the fuse box. If the PCs still need too much, the last ones stay off.</summary>
    public void ResetFuse()
    {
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
                if (order.Upgrade == "fuse")
                {
                    State.FuseLevel++;
                }
                else
                {
                    State.CoolingLevel++;
                }

                Report(GameEventType.UpgradeInstalled, order.Name);
            }
        }
    }

    private double GetHeat() => RunningPcs.Sum(pc =>
        GetPcWatts(pc) * (1 - (Parts.Get(pc.Parts[PartKinds.Cooler]).Cools + Parts.Get(pc.Parts[PartKinds.Case]).Cools) / 100));

    private int FindGpuSlot(Pc pc) => Enumerable.Range(0, CountGpuSlots(pc)).Where(index => pc.Gpus[index] == null).DefaultIfEmpty(-1).First();

    private bool BuyUpgrade(GarageLevel? level, string upgrade)
    {
        return level != null && State.Orders.All(order => order.Upgrade != upgrade) && Pay(level.Price, level.Name)
            && AddOrder(new Order { Name = level.Name, Upgrade = upgrade }, Balance.DeliverySeconds);
    }

    private bool AddOrder(Order order, double seconds)
    {
        order.SecondsLeft = order.SecondsTotal = seconds;
        State.Orders.Add(order);
        return true;
    }

    private bool Pay(double price, string name)
    {
        if (State.Money < price)
        {
            return false;
        }

        State.Money -= price;
        Report(GameEventType.Purchase, name, price);
        return true;
    }
}
