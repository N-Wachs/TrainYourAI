using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainYourAI.Simulation.Updates;

/// <summary>A version of the game that can be downloaded.</summary>
/// <param name="Sha256">Checksum of the download, in small letters.</param>
/// <param name="FeatureNames">From the text of the release, empty if it has none.</param>
public sealed partial record ReleaseInfo(
    Version Version, DateOnly Date, Uri Page, Uri Download, long Bytes, string Sha256, IReadOnlyList<string> FeatureNames)
{
    private const string FileStart = "TrainYourAI-";
    private const string FileEnd = "-windows.zip";
    private const string HashStart = "sha256:";

    /// <summary>Reads the answer of GitHub about a release. Null if it is not a complete version of the game.</summary>
    public static ReleaseInfo? Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement release = document.RootElement;
        if (!VersionTag().IsMatch(GetText(release, "tag_name"))
            || !release.TryGetProperty("assets", out JsonElement assets)
            || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        JsonElement file = assets.EnumerateArray().FirstOrDefault(asset =>
            GetText(asset, "name").StartsWith(FileStart, StringComparison.Ordinal) && GetText(asset, "name").EndsWith(FileEnd, StringComparison.Ordinal));
        if (file.ValueKind != JsonValueKind.Object
            || !file.TryGetProperty("size", out JsonElement size)
            || !size.TryGetInt64(out long bytes)
            || !GetText(file, "digest").StartsWith(HashStart, StringComparison.Ordinal)
            || GetGitHubAddress(release, "html_url") is not { } page
            || GetGitHubAddress(file, "browser_download_url") is not { } download)
        {
            return null;
        }

        DateTimeOffset date = DateTimeOffset.TryParse(GetText(release, "published_at"), CultureInfo.InvariantCulture, out DateTimeOffset published)
            ? published
            : DateTimeOffset.Now;
        return new ReleaseInfo(
            Version.Parse(GetText(release, "tag_name")[1..]),
            DateOnly.FromDateTime(date.LocalDateTime),
            page,
            download,
            bytes,
            GetText(file, "digest")[HashStart.Length..].ToLowerInvariant(),
            [.. FeatureLine().Matches(GetText(release, "body")).Select(match => match.Groups[1].Value)]);
    }

    private static string GetText(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    private static Uri? GetGitHubAddress(JsonElement element, string name) =>
        Uri.TryCreate(GetText(element, name), UriKind.Absolute, out Uri? address) && address is { Scheme: "https", Host: "github.com" } ? address : null;

    [GeneratedRegex(@"^v\d{1,5}\.\d{1,5}\.\d{1,5}$")]
    private static partial Regex VersionTag();

    /// <summary>The workflow writes every feature as "- **Name**: text".</summary>
    [GeneratedRegex(@"^- \*\*(.+?)\*\*", RegexOptions.Multiline)]
    private static partial Regex FeatureLine();
}
