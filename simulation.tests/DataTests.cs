using System.Text.RegularExpressions;

namespace TrainYourAI.Simulation.Tests;

/// <summary>Names that are written in the code and have to exist somewhere else.</summary>
public partial class DataTests
{
    /// <summary>With a wrong name a model would only get contracts that do not fit to it.</summary>
    [Fact]
    public void EveryKindHasItsContracts() =>
        Assert.Equal(TestGames.Data.Balance.Kinds.Select(kind => kind.Id).Order(), Game.ContractTemplates.Select(template => template.Kind).Distinct().Order());

    /// <summary>A missing sound is only a warning in the log of the game.</summary>
    [Fact]
    public void EverySoundHasAFile()
    {
        string game = Path.Combine(TestGames.ProjectFolder, "game");
        string[] names = [.. Directory.GetFiles(Path.Combine(game, "scripts"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => SoundCall().Matches(File.ReadAllText(file))).Select(match => match.Groups[1].Value).Distinct()];
        Assert.True(names.Length > 20);
        Assert.Empty(names.Where(name => !File.Exists(Path.Combine(game, "sounds", name + ".wav"))));
    }

    [GeneratedRegex("\\b(?:Play|PlayAt|PlaySound|CreateLoop)\\(\"([a-z_0-9]+)\"")]
    private static partial Regex SoundCall();
}
