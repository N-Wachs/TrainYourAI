using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using TrainYourAI.Simulation.Training;

namespace TrainYourAI.Simulation.Online;

public enum RefusalReason
{
    OtherVersion,
    WrongPassword,
    TooManyAttempts,
    Full,
    Removed,
    BadName,
}

/// <summary>Everything that is sent between the host and a guest.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$")]
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(CommandMessage), "command")]
[JsonDerivedType(typeof(StateRequest), "stateRequest")]
[JsonDerivedType(typeof(SignOfLife), "alive")]
[JsonDerivedType(typeof(PresenceMessage), "me")]
[JsonDerivedType(typeof(PresencesMessage), "others")]
[JsonDerivedType(typeof(TakePackage), "take")]
[JsonDerivedType(typeof(PutPackage), "put")]
[JsonDerivedType(typeof(PackageMessage), "package")]
[JsonDerivedType(typeof(PowerAfterwards), "powerAfterwards")]
[JsonDerivedType(typeof(EditMessage), "edit")]
[JsonDerivedType(typeof(PlanMessage), "plan")]
[JsonDerivedType(typeof(Refused), "refused")]
[JsonDerivedType(typeof(Welcome), "welcome")]
[JsonDerivedType(typeof(PlayersChanged), "players")]
[JsonDerivedType(typeof(StateMessage), "state")]
[JsonDerivedType(typeof(CommandRefused), "commandRefused")]
[JsonDerivedType(typeof(Goodbye), "goodbye")]
public abstract record OnlineMessage
{
    /// <summary>A guest only sends names, a password and commands.</summary>
    public const int LongestFromGuest = 16 * 1024;

    /// <summary>A very late game has about 300 KB, so this is only a protection.</summary>
    public const int LongestFromHost = 16 * 1024 * 1024;

    private const int LongestUncompressed = 500;
    private const byte Plain = 0;
    private const byte Compressed = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public byte[] Write()
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(this, Options);
        if (bytes.Length <= LongestUncompressed)
        {
            return [Plain, .. bytes];
        }

        using var result = new MemoryStream();
        result.WriteByte(Compressed);
        using (var packer = new DeflateStream(result, CompressionLevel.Fastest, true))
        {
            packer.Write(bytes);
        }

        return result.ToArray();
    }

    /// <summary>Null for everything that is no message.</summary>
    /// <param name="longest">A small message can become huge when it is unpacked, so the limit is for the unpacked one.</param>
    public static OnlineMessage? Read(byte[] bytes, int longest)
    {
        try
        {
            return bytes.Length < 2 || bytes.Length > longest + 1 ? null : bytes[0] switch
            {
                Plain => JsonSerializer.Deserialize<OnlineMessage>(bytes.AsSpan(1), Options),
                Compressed when Unpack(bytes, longest) is { } unpacked => JsonSerializer.Deserialize<OnlineMessage>(unpacked, Options),
                _ => null,
            };
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or InvalidDataException)
        {
            return null;
        }
    }

    private static byte[]? Unpack(byte[] bytes, int longest)
    {
        using var source = new DeflateStream(new MemoryStream(bytes, 1, bytes.Length - 1), CompressionMode.Decompress);
        using var result = new MemoryStream();
        var part = new byte[16 * 1024];
        while (source.Read(part) is > 0 and int count)
        {
            if (result.Length + count > longest)
            {
                return null;
            }

            result.Write(part, 0, count);
        }

        return result.ToArray();
    }
}

// ---------- from a guest ----------

/// <summary>The first message of every guest.</summary>
public sealed record Hello(string Version, string Name, string? Password) : OnlineMessage
{
    /// <summary>Nobody reads the password in a log.</summary>
    public override string ToString() => $"Hello {Name} {Version}";
}

public sealed record CommandMessage(GameCommand Command) : OnlineMessage;

/// <summary>Something is missing or different, the guest needs the whole state again.</summary>
public sealed record StateRequest : OnlineMessage;

/// <summary>The guest is still there, even if it does nothing. The host sends changes all the time and does not need this.</summary>
public sealed record SignOfLife : OnlineMessage;

public sealed record PresenceMessage([property: JsonPropertyName("v")] Presence Presence) : OnlineMessage;

/// <summary>Wants to carry the package. The host always answers with a <see cref="PackageMessage"/>.</summary>
public sealed record TakePackage : OnlineMessage;

public sealed record PutPackage(Spot Place) : OnlineMessage;

/// <summary>The player is ready, but others still work on this machine. It starts when the last one has left.</summary>
public sealed record PowerAfterwards(int Machine) : OnlineMessage;

/// <summary>A change of the plan for the next training.</summary>
/// <param name="Number">Counts up, so the guest knows which of its changes the host has seen.</param>
public sealed record EditMessage(int Number, PlanEdit Edit) : OnlineMessage;

// ---------- from the host ----------

/// <summary>Only the players who have moved, by their numbers.</summary>
public sealed record PresencesMessage([property: JsonPropertyName("v")] Dictionary<int, Presence> Presences) : OnlineMessage;

public sealed record PackageMessage(PackageState Package) : OnlineMessage;

/// <param name="Seen">Number of the last change of this guest that the host has seen, whether it was possible or not.</param>
public sealed record PlanMessage(PlanState Plan, int Seen) : OnlineMessage;

/// <param name="AttemptsLeft">Only for a wrong password.</param>
public sealed record Refused(RefusalReason Reason, int AttemptsLeft) : OnlineMessage;

/// <param name="Number">The number of the guest who gets this.</param>
public sealed record Welcome(int Number, string LobbyName, List<OnlinePlayer> Players, StateUpdate State) : OnlineMessage;

public sealed record PlayersChanged(List<OnlinePlayer> Players) : OnlineMessage;

public sealed record StateMessage(StateUpdate Update) : OnlineMessage;

/// <summary>The command came too late or the money was already spent.</summary>
public sealed record CommandRefused(string Reason) : OnlineMessage;

/// <param name="IsRemoved">True if the host has removed this guest, false if the lobby is closed.</param>
public sealed record Goodbye(bool IsRemoved) : OnlineMessage;
