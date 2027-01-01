using System.Text.Json.Serialization;

namespace TrainYourAI.Simulation.Online;

/// <summary>What a player does, shown as a small picture above the figure.</summary>
public enum Activity
{
    Walking,
    AtMonitor,
    AtMachine,
    InMenu,
}

/// <summary>
/// Where a player stands and looks, sent many times per second. Nothing of it belongs to the rules of the game.
/// Short names and no empty values, because there are so many of these messages.
/// </summary>
public sealed record Presence
{
    /// <summary>The page with the plan for the next training.</summary>
    public const string TrainingPage = "Training";

    private const float Farthest = 100;
    private const int LongestText = 80;

    [JsonPropertyName("x"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float X { get; init; }

    [JsonPropertyName("y"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Y { get; init; }

    [JsonPropertyName("z"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Z { get; init; }

    /// <summary>View direction in radians.</summary>
    [JsonPropertyName("r"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Yaw { get; init; }

    [JsonPropertyName("p"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float Pitch { get; init; }

    [JsonPropertyName("a"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Activity Activity { get; init; }

    /// <summary>Number of the machine on which the player works, only with <see cref="Activity.AtMachine"/>.</summary>
    [JsonPropertyName("m"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Machine { get; init; }

    /// <summary>The object under the crosshair or the part under the mouse. The garage knows the names.</summary>
    [JsonPropertyName("l"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? LooksAt { get; init; }

    /// <summary>Open page of the PC, null while the player is not at the monitor.</summary>
    [JsonPropertyName("g"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Page { get; init; }

    /// <summary>What is chosen on this page, see <see cref="Choices"/>.</summary>
    [JsonPropertyName("s"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Selection { get; init; }

    /// <summary>The cursor in the coordinates of the interface.</summary>
    [JsonPropertyName("u"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float CursorX { get; init; }

    [JsonPropertyName("v"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float CursorY { get; init; }

    /// <summary>Without digits that nobody can see. Also the protection against senseless values of others.</summary>
    public Presence Clean() => this with
    {
        X = Limit(X, 3),
        Y = Limit(Y, 3),
        Z = Limit(Z, 3),
        Yaw = float.IsFinite(Yaw) ? MathF.Round(MathF.IEEERemainder(Yaw, MathF.Tau), 3) : 0,
        Pitch = float.IsFinite(Pitch) ? MathF.Round(Math.Clamp(Pitch, -1.6f, 1.6f), 3) : 0,
        Activity = Enum.IsDefined(Activity) ? Activity : Activity.Walking,
        LooksAt = Shorten(LooksAt),
        Page = Shorten(Page),
        Selection = Shorten(Selection),
        CursorX = float.IsFinite(CursorX) ? MathF.Round(Math.Clamp(CursorX, 0, 1600)) : 0,
        CursorY = float.IsFinite(CursorY) ? MathF.Round(Math.Clamp(CursorY, 0, 900)) : 0,
    };

    private static float Limit(float value, int digits) => float.IsFinite(value) ? MathF.Round(Math.Clamp(value, -Farthest, Farthest), digits) : 0;

    private static string? Shorten(string? text) => text is { Length: > LongestText } ? text[..LongestText] : text;
}

/// <summary>
/// What a player has chosen on a page, as names with a space between them, for example "pc:2 job:Rsi ~preset:fast".
/// A name with the mark changes nothing at the place of the other things.
/// </summary>
public static class Choices
{
    public const char Mark = '~';

    /// <summary>Only then a cursor points at the same thing for both players.</summary>
    public static bool ShowTheSame(string first, string second) =>
        first == second || GetNames(first).Where(IsImportant).SequenceEqual(GetNames(second).Where(IsImportant));

    public static IReadOnlyList<string> GetNames(string selection) => selection.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static bool IsImportant(string name) => name[0] != Mark;
}

/// <summary>A place on the floor.</summary>
public sealed record Spot(float X, float Y, float Z, float Yaw);

/// <summary>
/// The one package of the garage. Only one player can carry it. What is in it belongs to the state of the game.
/// </summary>
/// <param name="Carrier">Number of the player, null while it lies on the floor.</param>
/// <param name="Place">Null if it still lies at the garage door.</param>
public sealed record PackageState(int? Carrier, Spot? Place)
{
    public static readonly PackageState AtDoor = new(null, null);
}

public static class OpenMachines
{
    /// <summary>The numbers of all machines on which somebody works.</summary>
    public static IReadOnlySet<int> Find(IEnumerable<Presence> presences) =>
        presences.Where(presence => presence.Activity == Activity.AtMachine).Select(presence => presence.Machine).ToHashSet();
}
