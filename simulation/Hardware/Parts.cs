using System.Collections.Concurrent;
using TrainYourAI.Simulation.Data;

namespace TrainYourAI.Simulation.Hardware;

public static class PartKinds
{
    public const string Case = "case";
    public const string Board = "board";
    public const string Cpu = "cpu";
    public const string Cooler = "cooler";
    public const string Ram = "ram";
    public const string Gpu = "gpu";
    public const string Ssd = "ssd";
    public const string Psu = "psu";

    /// <summary>Only for servers.</summary>
    public const string Network = "network";

    /// <summary>In the order in which a PC is built.</summary>
    public static readonly IReadOnlyList<string> All = [Case, Board, Cpu, Cooler, Ram, Ssd, Psu, Gpu];

    /// <summary>These lie in the free bays of a server, in any mix.</summary>
    public static readonly IReadOnlyList<string> Modules = [Gpu, Ram, Ssd, Cpu];

    /// <summary>Everything a server can hold. Power and network have a bay of their own.</summary>
    public static readonly IReadOnlyList<string> OfServers = [Psu, Network, .. Modules];
}

/// <summary>Parts of servers only fit into servers.</summary>
public static class PartForms
{
    public const string Pc = "pc";
    public const string Server = "server";
}

/// <summary>One product: every brand sells every tier.</summary>
public sealed record PartId(string Kind, int Tier, int Brand, string Form = PartForms.Pc);

/// <summary>A product with its name, price and values.</summary>
public sealed record PartInfo(
    PartId Id, string Name, Brand Brand, double Price, double Memory, double Speed, double Watts, double Provides,
    double Cools, int Slots, int Fits, int Search, double Answers, double Loss);

/// <summary>Turns a product into its values. Tiers after the end of the list are calculated, so there is always a next one.</summary>
public sealed class PartCatalog(GameData data)
{
    /// <summary>Products never change, and the rules ask for them hundreds of times per frame. Several threads may ask at the same time.</summary>
    private readonly ConcurrentDictionary<PartId, PartInfo> _known = new();

    public PartInfo Get(PartId id)
    {
        // Every other form counts as a PC. Such a wrong product is not remembered, somebody could send any number of them.
        if (id.Form is not (PartForms.Pc or PartForms.Server))
        {
            return Create(id);
        }

        // A kind, tier or brand that does not exist throws before anything is remembered.
        return _known.TryGetValue(id, out PartInfo? known) ? known : _known.GetOrAdd(id, Create(id));
    }

    private PartInfo Create(PartId id)
    {
        PartKind kind = data.GetKind(id.Kind, id.Form);
        Brand brand = kind.Brands[id.Brand];
        PartTier tier = GetTier(kind, id.Tier);
        return new PartInfo(
            id, $"{brand.Name} {brand.Prefix}{tier.Name}", brand, RoundPrice(tier.Price * brand.Price), tier.Memory * brand.Memory, brand.Speed,
            Math.Round(tier.Watts * brand.Watts), tier.Provides, tier.Cools + brand.Cools, tier.Slots, tier.Fits, tier.Search,
            Math.Round(tier.Answers * brand.Speed), tier.Loss / brand.Speed);
    }

    public int CountTiers(string kind, string form = PartForms.Pc) => data.GetKind(kind, form) is { Growth: null } fixedKind ? fixedKind.Tiers.Count : int.MaxValue;

    private static PartTier GetTier(PartKind kind, int index)
    {
        if (index < kind.Tiers.Count)
        {
            return kind.Tiers[index];
        }

        TierGrowth growth = kind.Growth ?? throw new ArgumentOutOfRangeException(nameof(index));
        PartTier last = kind.Tiers[^1];
        int steps = index - kind.Tiers.Count + 1;
        string letters = new(last.Name.TakeWhile(char.IsLetter).ToArray());
        double provides = RoundWatts(last.Provides * Math.Pow(growth.Provides, steps));
        return last with
        {
            // Power supplies are named after their watts, all other parts have a number.
            Name = provides >= 10_000_000 ? FormattableString.Invariant($"{provides / 1e6:0.#} MW")
                : provides >= 10_000 ? FormattableString.Invariant($"{provides / 1000:0} kW")
                : provides > 0 ? FormattableString.Invariant($"{provides:0} W") : letters + (index + 1),
            Provides = provides,
            Answers = last.Answers + growth.Answers * steps,
            Loss = last.Loss * Math.Pow(growth.Loss, steps),
            Price = last.Price * Math.Pow(growth.Price, steps),
            Memory = last.Memory * Math.Pow(growth.Memory, steps),
            Watts = last.Watts > 0 ? last.Watts + growth.Watts * steps : 0,
        };
    }

    /// <summary>Two digits are enough for watts.</summary>
    public static double RoundWatts(double watts)
    {
        double step = watts < 100 ? 1 : Math.Pow(10, Math.Floor(Math.Log10(watts)) - 1);
        return Math.Round(watts / step) * step;
    }

    public static double RoundPrice(double price)
    {
        double step = Math.Pow(10, Math.Max(0, Math.Floor(Math.Log10(price)) - 2));
        return Math.Round(price / step) * step;
    }
}

/// <summary>One machine: a PC or a server.</summary>
public sealed class Pc
{
    /// <summary>Free bays of a server, power and network are extra.</summary>
    public const int BayCount = 5;

    private static readonly string[] NeededByServer = [PartKinds.Psu, PartKinds.Network, PartKinds.Gpu];

    /// <summary>One of <see cref="PartForms"/>.</summary>
    public string Form { get; set; } = PartForms.Pc;

    public MachineJob Job { get; set; } = new();

    /// <summary>All parts except the GPUs.</summary>
    public Dictionary<string, PartId> Parts { get; set; } = [];

    /// <summary>One entry per slot of the board, null if the slot is empty.</summary>
    public List<PartId?> Gpus { get; set; } = [null, null, null, null];

    /// <summary>The modules of a server, null for an empty bay. A PC has no bays.</summary>
    public List<PartId?> Bays { get; set; } = [];

    public bool IsOn { get; set; }

    public static Pc CreateServer() => new() { Form = PartForms.Server, Gpus = [], Bays = [.. new PartId?[BayCount]] };

    public IEnumerable<PartId> AllParts
    {
        get
        {
            // Asked many times per frame, so without the detour over several lists.
            foreach (PartId part in Parts.Values)
            {
                yield return part;
            }

            foreach (PartId? gpu in Gpus)
            {
                if (gpu != null)
                {
                    yield return gpu;
                }
            }

            foreach (PartId? module in Bays)
            {
                if (module != null)
                {
                    yield return module;
                }
            }
        }
    }

    public bool IsServer => Form == PartForms.Server;

    /// <summary>All parts of a kind, for example the GPUs of a PC or the GPU modules of a server.</summary>
    public IEnumerable<PartId> GetParts(string kind) => AllParts.Where(part => part.Kind == kind);

    /// <summary>A server runs with power, network and one GPU module, a PC needs all eight kinds.</summary>
    public IEnumerable<string> MissingKinds => IsServer
        ? NeededByServer.Where(kind => !GetParts(kind).Any())
        : PartKinds.All.Where(kind => kind == PartKinds.Gpu ? Gpus.All(gpu => gpu == null) : !Parts.ContainsKey(kind));

    public bool IsComplete => !MissingKinds.Any();
}

/// <summary>Something on its way to the garage, or a download.</summary>
public sealed class Order
{
    public const string Fuse = "fuse";
    public const string Cooling = "cooling";

    public int Id { get; set; }

    public required string Name { get; set; }

    public PartId? Part { get; set; }

    public string? DatasetId { get; set; }

    /// <summary><see cref="Fuse"/> or <see cref="Cooling"/> for the next level of the garage technology.</summary>
    public string? Upgrade { get; set; }

    public double SecondsLeft { get; set; }

    public double SecondsTotal { get; set; }
}
