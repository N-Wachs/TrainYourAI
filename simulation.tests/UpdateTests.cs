using System.Text.Json;
using System.Text.Json.Nodes;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Simulation.Tests;

public class UpdateTests
{
    private static readonly UpdateLog Log = UpdateLog.Load(File.ReadAllText(FindLog()));

    [Fact]
    public void TheNewestVersionIsAlwaysFirst()
    {
        Version[] versions = [.. Log.Entries.Select(entry => entry.Version)];
        Assert.Equal(versions.OrderDescending().Distinct(), versions);
        Assert.Equal(Log.Entries.Select(entry => entry.Date).OrderDescending(), Log.Entries.Select(entry => entry.Date));
        Assert.All(versions, version => Assert.Equal(3, version.ToString().Split('.').Length));
    }

    [Fact]
    public void EveryEntryHasTexts()
    {
        Assert.All(Log.Entries, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.NotEmpty(entry.Features);
            Assert.All(entry.Features, feature => Assert.False(string.IsNullOrWhiteSpace(feature.Name) || string.IsNullOrWhiteSpace(feature.Text)));
        });
    }

    [Fact]
    public void OnlyNewerVersionsAreNew()
    {
        Assert.Empty(Log.GetNewSince(Log.Current));
        Assert.Equal(Log.Entries, Log.GetNewSince(new Version(0, 0, 1)));
        Assert.DoesNotContain(Log.GetNewSince(new Version(1, 0, 0)), entry => entry.Version == new Version(1, 0, 0));
    }

    [Fact]
    public void ReadsARelease()
    {
        ReleaseInfo release = ReleaseInfo.Read(CreateRelease().ToJsonString())!;
        Assert.Equal(new Version(1, 10, 0), release.Version);
        Assert.Equal(310, release.Bytes);
        Assert.Equal("ab12", release.Sha256);
        Assert.Equal(["Racks", "What's new"], release.FeatureNames);
        Assert.True(release.Version > new Version(1, 9, 0));
    }

    [Theory]
    [InlineData("tag_name", "test-build")]
    [InlineData("tag_name", "v1.2")]
    [InlineData("html_url", "http://github.com/page")]
    public void IgnoresOtherReleases(string name, string value)
    {
        JsonObject release = CreateRelease();
        release[name] = value;
        Assert.Null(ReleaseInfo.Read(release.ToJsonString()));
    }

    [Theory]
    [InlineData("name", "buildv1.zip")]
    [InlineData("digest", null)]
    [InlineData("browser_download_url", "https://example.com/game.zip")]
    public void IgnoresOtherFiles(string name, string? value)
    {
        JsonObject release = CreateRelease();
        release["assets"]![0]![name] = value;
        Assert.Null(ReleaseInfo.Read(release.ToJsonString()));
    }

    private static JsonObject CreateRelease() => JsonSerializer.SerializeToNode(new
    {
        tag_name = "v1.10.0",
        html_url = "https://github.com/N-Wachs/TrainYourAI/releases/tag/v1.10.0",
        published_at = "2027-01-04T12:00:00Z",
        body = "Text\r\n\r\n- **Racks**: Fill them.\r\n- **What's new**: See it.",
        assets = new[]
        {
            new
            {
                name = "TrainYourAI-1.10.0-windows.zip",
                size = 310,
                digest = "sha256:AB12",
                browser_download_url = "https://github.com/N-Wachs/TrainYourAI/releases/download/v1.10.0/TrainYourAI-1.10.0-windows.zip",
            },
        },
    })!.AsObject();

    private static string FindLog()
    {
        string? folder = AppContext.BaseDirectory;
        string file;
        while (!File.Exists(file = Path.Combine(folder!, "game", "data", "update_log.json")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return file;
    }
}
