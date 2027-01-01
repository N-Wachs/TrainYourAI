using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Online;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation;

/// <summary>What the market would pay for a model with its current bits.</summary>
/// <param name="Size">Share of the full size, 0.25 to 1.</param>
public sealed record Offer(double Size, double Quality, string Devices, double Buyers, double StartValue, double Novelty);

public sealed partial class Game
{
    public const int LayerCount = 12;

    // The most sensitive value for the length of the game, together with the price growth of the GPUs.
    private const double MarketFactor = 5.2;
    // Helps the first small models, later it does not matter.
    private const double SmallModelBonus = 15_000;
    private const double TrendSeconds = 120;
    private const double TrendPause = 400;

    /// <summary>Fewer bits make a model smaller, so it runs on more devices.</summary>
    public static readonly IReadOnlyList<(string Name, double UpTo, double Buyers)> Devices =
        [("Servers only", 1, 1), ("Laptops too", 0.5, 1.4), ("Even phones", 0.35, 1.9)];

    public double Income => State.Releases.Keys.Sum(GetIncome);

    /// <summary>Electricity per second, never more than about a third of the income.</summary>
    public double ElectricityCost => Math.Min(Income * 0.35, RunningPcs.SelectMany(pc => pc.GetParts(PartKinds.Gpu)).Sum(gpu =>
        0.05 * GetBaseValue(Parts.Get(gpu).Memory) * Parts.Get(gpu).Watts / Parts.Get(gpu with { Brand = 0 }).Watts));

    public double GetIncome(string kind)
    {
        if (!State.Releases.TryGetValue(kind, out Release? release))
        {
            return 0;
        }

        return release.StartValue * GetValueShare(release.Age) * (State.Trend?.Kind == kind ? 2 : 1);
    }

    /// <summary>The value sinks: half of the way to its lowest point in 3 minutes.</summary>
    public double GetValueShare(double age) => Balance.Floor + (1 - Balance.Floor) * Math.Pow(0.5, age / Balance.HalfLife);

    /// <summary>
    /// A clearly bigger model brings the full value, a fresh one of the same size still 70 %, so a training always pays.
    /// 0 if it is worse than what is on sale.
    /// </summary>
    public double GetNovelty(AiModel model)
    {
        if (!State.Releases.TryGetValue(model.Kind, out Release? release))
        {
            return 1;
        }

        double growth = model.Parameters * model.Quality / (release.Parameters * release.ModelQuality);
        return growth < 0.9 ? 0 : Math.Clamp(0.7 + 0.3 * Math.Log(growth) / Math.Log(1.8), 0.7, 1);
    }

    /// <summary>Every model is released only once.</summary>
    public bool CanRelease(AiModel model) => !model.WasReleased && State.Models.Contains(model);

    public void SetLayerBits(AiModel model, int layer, int bits)
    {
        if (CanRelease(model) && bits is 16 or 8 or 4)
        {
            if (Send(new SetLayerBits(model.Id, layer, bits)))
            {
                return;
            }

            model.LayerBits[layer] = bits;
        }
    }

    public Offer GetOffer(AiModel model)
    {
        double size = model.LayerBits.Sum() / (16.0 * LayerCount);
        double loss = model.LayerBits.Select((bits, layer) =>
        {
            double sensitivity = model.LayerSensitivity[layer];
            return sensitivity * sensitivity * (bits == 16 ? 0 : bits == 8 ? 0.19 : 1.35);
        }).Sum() / 100;
        double quality = Math.Max(0.2, 1 - loss) * model.Quality;
        (string devices, _, double buyers) = Devices.Last(device => size <= device.UpTo + 0.001);
        double novelty = GetNovelty(model);
        double value = GetBaseMarketValue(model, quality, buyers) * novelty;
        return new Offer(size, quality, devices, buyers, value, novelty);
    }

    /// <summary>Base market value per second of a model without novelty decay, used for hosting contract payouts.</summary>
    internal double GetStandaloneMarketValue(AiModel model)
    {
        Offer offer = GetOffer(model);
        return GetBaseMarketValue(model, offer.Quality, offer.Buyers);
    }

    private double GetBaseMarketValue(AiModel model, double quality, double buyers) =>
        MarketFactor * GetBaseValue(model.Parameters) * GetKindValue(model.Kind, model.Mix) * Math.Pow(quality, 1.5) * buyers;

    public bool ReleaseModel(AiModel model)
    {
        Offer offer = GetOffer(model);
        if (!CanRelease(model) || offer.Novelty <= 0)
        {
            return false;
        }

        if (Send(new ReleaseModel(model.Id)))
        {
            return true;
        }

        model.WasReleased = true;
        State.Releases[model.Kind] = new Release
        {
            ModelId = model.Id,
            ModelName = model.Name,
            Parameters = model.Parameters,
            ModelQuality = model.Quality,
            Quality = offer.Quality,
            Buyers = offer.Buyers,
            StartValue = offer.StartValue,
        };
        Report(GameEventType.Released, model.Name, offer.StartValue);
        return true;
    }

    private static double GetBaseValue(double parameters) => 0.35 * Math.Sqrt((parameters + SmallModelBonus) / 1000);

    private void StepMarket(double seconds)
    {
        State.Money += (Income - ElectricityCost) * seconds;
        foreach (Release release in State.Releases.Values)
        {
            release.Age += seconds;
        }

        if (State.Trend is { } trend && ((trend.SecondsLeft -= seconds) <= 0 || !State.Releases.ContainsKey(trend.Kind)))
        {
            State.Trend = null;
            State.SecondsToTrend = TrendPause;
        }

        if (State.Trend == null && State.Releases.Count > 1 && (State.SecondsToTrend -= seconds) <= 0)
        {
            string[] kinds = [.. State.Releases.Keys];
            State.Trend = new Trend { Kind = kinds[_random.Next(kinds.Length)], SecondsLeft = TrendSeconds };
            Report(GameEventType.TrendStarted, Data.GetModelKind(State.Trend.Kind).Name);
        }
    }
}
