using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace TrainYourAI.Game.Garage;

/// <summary>A long lamp at the ceiling. The energies are the same as in the baked light, otherwise both do not fit together.</summary>
public sealed record LampPlan(
    Vector3 Position, Vector2 Size, float Energy, Color Color, Vector3 RotationDegrees, float Range, float Attenuation, float LightSize, float Specular);

public sealed record DeskLampPlan(
    Vector3 Position, Vector3 Direction, float Energy, Color Color, float Angle, float AngleAttenuation, float Attenuation, float Range, float LightSize);

public sealed record EmergencyLampPlan(Vector3 Position, float Energy, Color Color, float Range);

public sealed record ReflectionPlan(Vector3 Position, Vector3 Size, Vector3 OriginOffset, float MaxDistance);

/// <param name="PackageStart">Middle of the lower edge of the hatch in the garage door.</param>
/// <param name="Package">Where the package lies after its way through the hatch.</param>
public sealed record HatchPlan(Vector3 PackageStart, Vector3 Package);

public sealed record PlayerPlan(Vector3 Position, Vector3 LookAt);

public sealed record PlacePlan(Vector3 Position, float YawDegrees)
{
    public Transform3D Transform => new(new Basis(Vector3.Up, Mathf.DegToRad(YawDegrees)), Position);
}

/// <param name="OpenYawDegrees">How far this PC turns until its open side faces the room.</param>
public sealed record PcPlan(string Place, float OpenYawDegrees);

/// <param name="Cooling">Null if the box is always there, otherwise from which cooling on (1 to 5).</param>
public sealed record BoxPlan(string Name, Vector3 Center, Vector3 Size, int? Cooling);

/// <summary>Everything about a room that is not in its model: places, lamps, collision. Made by blender/room/make_garages.py.</summary>
public sealed record RoomPlan(
    Vector3 Size, LampPlan[] Lamps, DeskLampPlan DeskLamp, EmergencyLampPlan EmergencyLamp, ReflectionPlan ReflectionProbe, HatchPlan Hatch,
    PlayerPlan Player, Dictionary<string, PlacePlan> Places, PcPlan[] Pcs, string[] Racks, BoxPlan[] Collision,
    Dictionary<string, Dictionary<string, JsonElement>> WallMaterials)
{
    private const int RoomCount = 3;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new Vector2Reader(), new Vector3Reader(), new ColorReader() },
    };

    /// <summary>1 to 3, the number in the names of the files.</summary>
    [JsonIgnore]
    public int Number { get; private init; }

    /// <summary>The last garage is the same workshop with a second rack.</summary>
    public static int GetRoomNumber(int garageLevel) => Math.Clamp(garageLevel + 1, 1, RoomCount);

    public static RoomPlan Load(int number)
    {
        string path = $"res://models/room/garage_{number}.json";
        RoomPlan plan = JsonSerializer.Deserialize<RoomPlan>(Godot.FileAccess.GetFileAsString(path), Options)
            ?? throw new InvalidDataException($"{path} is empty");
        return plan with { Number = number };
    }

    public Transform3D GetPlace(string name) => Places[name].Transform;

    /// <summary>A colour, a pair of numbers or a number for the material of a wall.</summary>
    public static Variant ReadValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => new Color(value.GetString()!),
        JsonValueKind.Array when value.GetArrayLength() == 2 => value.Deserialize<Vector2>(Options),
        JsonValueKind.Array => value.Deserialize<Color>(Options),
        _ => value.GetSingle(),
    };

    private static float[] ReadNumbers(ref Utf8JsonReader reader) => JsonSerializer.Deserialize<float[]>(ref reader)!;

    private sealed class Vector2Reader : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            ReadNumbers(ref reader) is [var x, var y] ? new Vector2(x, y) : throw new JsonException();

        public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options) => throw new NotSupportedException();
    }

    private sealed class Vector3Reader : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            ReadNumbers(ref reader) is [var x, var y, var z] ? new Vector3(x, y, z) : throw new JsonException();

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options) => throw new NotSupportedException();
    }

    private sealed class ColorReader : JsonConverter<Color>
    {
        public override Color Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            ReadNumbers(ref reader) is [var red, var green, var blue] ? new Color(red, green, blue) : throw new JsonException();

        public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
