using System.Diagnostics;
using TrainYourAI.Simulation.Language;

namespace TrainYourAI.Simulation.Tests;

/// <summary>These tests run alone after all others, otherwise they would measure how busy the processor is.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class TimingCollection
{
    public const string Name = "Timing";
}

/// <summary>What the player would notice as a pause has to be quick.</summary>
[Collection(TimingCollection.Name)]
public class TimingTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly TokenizerRules _rules = new(TestGames.Data);

    [Fact]
    public void ThousandsOfTokensAreMeasuredQuickly()
    {
        List<string> tokens = TokenTests.CreateTokens(new Random(4), 5000);
        Assert.Equal(5000, tokens.Count);
        var mix = TokenTests.AllDatasets.ToDictionary(id => id, _ => 1.0);
        _rules.MeasureMix(tokens, mix);
        double best = double.PositiveInfinity;
        for (int round = 0; round < 10; round++)
        {
            // A changed list has to be prepared and measured again.
            tokens.RemoveAt(tokens.Count - 1);
            var watch = Stopwatch.StartNew();
            _rules.MeasureMix(tokens, mix);
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }

        var known = Stopwatch.StartNew();
        _rules.MeasureMix(tokens, mix);
        output.WriteLine($"measured in {best:0.00} ms, known in {known.Elapsed.TotalMilliseconds:0.000} ms");
        Assert.True(best < 50, $"{best} ms");
    }

    [Fact]
    public void AnalysisIsQuick()
    {
        List<string> tokens = TokenTests.CreateTokens(new Random(6), 1000);
        double best = double.PositiveInfinity;
        for (int round = 0; round < 10; round++)
        {
            tokens.RemoveAt(tokens.Count - 1);
            var watch = Stopwatch.StartNew();
            _rules.Analyze(tokens, TokenTests.AllDatasets, 100);
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }

        output.WriteLine($"analysed in {best:0.00} ms");
        Assert.True(best < 200, $"{best} ms");
    }
}
