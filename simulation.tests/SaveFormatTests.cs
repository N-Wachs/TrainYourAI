using System.Text.Json;
using System.Text.Json.Nodes;
using TrainYourAI.Simulation.Hardware;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Tests;

/// <summary>
/// Save games of published versions, each with a model on the market, a training and every job its version knew. They were made with
/// the rules of that version and must never be changed or made again. If a test fails here, players would lose something.
/// </summary>
public class SaveFormatTests
{
    /// <summary>Calculated from the other values, only written because they are public. Nothing reads them.</summary>
    private static readonly string[] Calculated = ["AllParts", "IsServer", "MissingKinds", "IsComplete"];

    public static TheoryData<string> Versions => new() { "v1.1.0", "v1.3.0", "v1.5.3" };

    /// <summary>A renamed or removed value would be missing in the new save game.</summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public void NothingOfAnOldSaveGameIsLost(string version)
    {
        string old = ReadSave(version);
        List<string> lost = [];
        // Not with Game.Load, that also adapts tokenizers to the rules of today.
        GameState state = JsonSerializer.Deserialize<GameState>(old)!;
        Compare(JsonNode.Parse(old), JsonNode.Parse(JsonSerializer.Serialize(state)), "", lost);
        Assert.Empty(lost);
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void AnOldSaveGameCanBePlayedOn(string version)
    {
        Game game = Game.Load(TestGames.Data, ReadSave(version));
        MachineJobType[] jobs = version == "v1.1.0"
            ? [MachineJobType.Training, MachineJobType.Rsi, MachineJobType.TokenSearch]
            : [MachineJobType.Training, MachineJobType.Rsi, MachineJobType.TokenSearch, MachineJobType.TokenOptimize, MachineJobType.Contract];
        Assert.Equal(jobs, game.State.Pcs.Select(pc => pc.Job.Type));
        Assert.Equal(1, game.State.GarageLevel);
        Assert.Equal(10_000, game.State.BestParameters);
        Assert.Equal(10_000, game.State.Models.Single().Parameters);
        Assert.True(game.State.Models.Single().WasReleased);
        Assert.Equal(9000, game.State.Run!.Parameters);
        Assert.Equal(["letters"], game.State.Pcs[1].Job.FocusIds);
        Assert.Equal(new PartId(PartKinds.Ram, 2, 1), game.State.Inventory.Single());
        Assert.Equal(new PartId(PartKinds.Gpu, 1, 2), game.State.Package.Single());
        Assert.Equal(new PartId(PartKinds.Cooler, 1, 0), game.State.Orders.Single().Part);

        double money = game.State.Money;
        double[] progress = [.. game.State.Pcs.Select(GetProgress)];
        TestGames.Wait(game, 30);
        Assert.True(game.State.Money > money);
        Assert.All(progress.Zip(game.State.Pcs.Select(GetProgress)), pair => Assert.True(pair.First < 0 || pair.Second > pair.First));
    }

    /// <summary>They are saved as numbers, so a new one may only be added at the end.</summary>
    [Fact]
    public void SavedNumbersKeepTheirMeaning()
    {
        Assert.Equal(
            ["Free", "Training", "Rsi", "TokenSearch", "TokenOptimize", "Contract"], Enum.GetValues<MachineJobType>().Select(type => type.ToString()));
        Assert.Equal(["PickBest", "SortAnswers", "GoodOrBad", "FindMistake"], Enum.GetValues<TaskType>().Select(type => type.ToString()));
    }

    /// <summary>-1 for jobs that can rightly pause.</summary>
    private static double GetProgress(Pc pc) => pc.Job.Type switch
    {
        MachineJobType.TokenSearch => pc.Job.Attempts + pc.Job.Seconds,
        MachineJobType.Contract => pc.Job.ContractElapsed,
        _ => -1,
    };

    private static string ReadSave(string version) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "saves", version + ".json"));

    private static void Compare(JsonNode? old, JsonNode? now, string path, List<string> lost)
    {
        switch (old)
        {
            case JsonObject values:
                foreach ((string name, JsonNode? value) in values.Where(entry => !Calculated.Contains(entry.Key)))
                {
                    if (now is JsonObject current && current.ContainsKey(name))
                    {
                        Compare(value, current[name], $"{path}/{name}", lost);
                    }
                    else
                    {
                        lost.Add($"{path}/{name} is missing");
                    }
                }

                break;
            case JsonArray list when now is JsonArray current && current.Count == list.Count:
                for (int index = 0; index < list.Count; index++)
                {
                    Compare(list[index], current[index], $"{path}/{index}", lost);
                }

                break;
            default:
                if (!JsonNode.DeepEquals(old, now))
                {
                    lost.Add($"{path} was {old?.ToJsonString()} and is {now?.ToJsonString()}");
                }

                break;
        }
    }
}
