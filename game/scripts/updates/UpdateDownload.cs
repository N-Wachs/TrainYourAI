using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using TrainYourAI.Simulation.Updates;

namespace TrainYourAI.Game.Updates;

/// <summary>Looks for a new version on GitHub, downloads it and starts its installer.</summary>
public sealed class UpdateDownload(UpdateFolder folder)
{
    private const string NewestRelease = "https://api.github.com/repos/N-Wachs/TrainYourAI/releases/latest";
    private const int BufferBytes = 1 << 17;

    private static readonly TimeSpan LongestCheck = TimeSpan.FromSeconds(10);

    /// <summary>So long without any new data the connection counts as lost.</summary>
    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(30);

    private static readonly System.Net.Http.HttpClient Client = CreateClient();

    private long _loadedBytes;

    /// <summary>Read by the display while another thread is loading.</summary>
    public long LoadedBytes => Interlocked.Read(ref _loadedBytes);

    /// <summary>Null if there is nothing newer, and also without internet: nobody needs a message about that.</summary>
    public static async Task<ReleaseInfo?> FindNewer(Version current)
    {
        try
        {
            using var limit = new CancellationTokenSource(LongestCheck);
            string answer = await Client.GetStringAsync(NewestRelease, limit.Token).ConfigureAwait(false);
            return ReleaseInfo.Read(answer) is { } release && release.Version > current ? release : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <exception cref="InvalidDataException">The file is not the one of the release.</exception>
    public async Task Load(ReleaseInfo release, CancellationToken cancel)
    {
        Interlocked.Exchange(ref _loadedBytes, 0);
        using CancellationTokenSource silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        silence.CancelAfter(LongestSilence);
        using HttpResponseMessage answer = await Client
            .GetAsync(release.Download, HttpCompletionOption.ResponseHeadersRead, silence.Token).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using Stream source = await answer.Content.ReadAsStreamAsync(silence.Token).ConfigureAwait(false);
        await using (FileStream file = File.Create(folder.Zip))
        {
            byte[] buffer = new byte[BufferBytes];
            int count;
            while ((count = await source.ReadAsync(buffer, silence.Token).ConfigureAwait(false)) > 0)
            {
                silence.CancelAfter(LongestSilence);
                if (Interlocked.Add(ref _loadedBytes, count) > release.Bytes)
                {
                    throw new InvalidDataException("The download is bigger than the release");
                }

                hash.AppendData(buffer, 0, count);
                await file.WriteAsync(buffer.AsMemory(0, count), silence.Token).ConfigureAwait(false);
            }
        }

        if (Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() != release.Sha256)
        {
            throw new InvalidDataException("The checksum of the download is wrong");
        }
    }

    /// <summary>Unpacks the new version and starts it without a window. It waits until this game is closed, then it installs itself.</summary>
    public void StartInstaller()
    {
        ZipFile.ExtractToDirectory(folder.Zip, folder.Unpacked, true);
        File.Delete(folder.Zip);
        string exe = Directory.EnumerateFiles(folder.Unpacked, UpdateFolder.ExeName, SearchOption.AllDirectories).FirstOrDefault()
            ?? throw new InvalidDataException("The download does not contain the game");
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
        foreach (string argument in new[] { "--headless", "--", UpdateInstaller.Argument, System.Environment.ProcessId.ToString(), folder.Game })
        {
            start.ArgumentList.Add(argument);
        }

        using Process? installer = Process.Start(start);
    }

    private static System.Net.Http.HttpClient CreateClient()
    {
        var client = new System.Net.Http.HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TrainYourAI");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
