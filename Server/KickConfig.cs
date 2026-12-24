using System.Text.Json;
using System.Text.Json.Serialization;

namespace ThisIsSparta.Server;

// The client's Settings.cs must match these names.
public class DoorSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Each door needs a random number of hits between these two. Misses don't count.</summary>
    [JsonPropertyName("hitsToOpenMin")]
    public int HitsToOpenMin { get; set; } = 3;

    [JsonPropertyName("hitsToOpenMax")]
    public int HitsToOpenMax { get; set; } = 5;

    /// <summary>Chance for any hit to open the door at once, before the hits above are reached.</summary>
    [JsonPropertyName("instantOpenChancePercent")]
    public double InstantOpenChancePercent { get; set; }

    [JsonPropertyName("instantOpenChancePercentAtMaxStrength")]
    public double InstantOpenChancePercentAtMaxStrength { get; set; } = 60;

    /// <summary>The circle takes 3 / speed seconds to close. The gym goes from 2 up to 4.</summary>
    [JsonPropertyName("circleSpeed")]
    public double CircleSpeed { get; set; } = 2.5;

    /// <summary>Width of the band the ring must be in. The gym goes from 0.1 down to 0.05.</summary>
    [JsonPropertyName("successZoneSize")]
    public double SuccessZoneSize { get; set; } = 0.085;

    /// <summary>0 = the very end of the shrink, 1 = the start. The gym goes from 0.45 down to 0.1.</summary>
    [JsonPropertyName("successZonePosition")]
    public double SuccessZonePosition { get; set; } = 0.35;

    [JsonPropertyName("secondsBeforeCircleAppears")]
    public double SecondsBeforeCircleAppears { get; set; } = 0.5;
}

public class StrengthSettings
{
    [JsonPropertyName("affectsOpenChance")]
    public bool AffectsOpenChance { get; set; } = true;

    [JsonPropertyName("affectsCircleSpeed")]
    public bool AffectsCircleSpeed { get; set; } = true;

    [JsonPropertyName("circleSlowdownPercentAtMaxStrength")]
    public double CircleSlowdownPercentAtMaxStrength { get; set; } = 20;
}

public class KickConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("strength")]
    public StrengthSettings Strength { get; set; } = new();

    [JsonPropertyName("woodenDoors")]
    public DoorSettings WoodenDoors { get; set; } = DefaultWooden();

    [JsonPropertyName("metalDoors")]
    public DoorSettings MetalDoors { get; set; } = DefaultMetal();

    [JsonPropertyName("markedRoomDoors")]
    public DoorSettings MarkedRoomDoors { get; set; } = DefaultMarked();

    [JsonPropertyName("markedRoomKeyIds")]
    public List<string> MarkedRoomKeyIds { get; set; } = DefaultKeyIds();

    /// <summary>Copies into this instance, because SIC keeps a reference to it.</summary>
    public void CopyFrom(KickConfig other)
    {
        var copy = JsonSerializer.Deserialize<KickConfig>(JsonSerializer.Serialize(other))!;
        Enabled = copy.Enabled;
        Strength = copy.Strength ?? new();
        WoodenDoors = copy.WoodenDoors ?? DefaultWooden();
        MetalDoors = copy.MetalDoors ?? DefaultMetal();
        MarkedRoomDoors = copy.MarkedRoomDoors ?? DefaultMarked();
        MarkedRoomKeyIds = copy.MarkedRoomKeyIds ?? DefaultKeyIds();
    }

    public KickConfig Clone()
    {
        var copy = new KickConfig();
        copy.CopyFrom(this);
        return copy;
    }

    private static DoorSettings DefaultWooden() => new()
    {
        InstantOpenChancePercentAtMaxStrength = 75, CircleSpeed = 2, SuccessZoneSize = 0.1, SuccessZonePosition = 0.45,
    };

    private static DoorSettings DefaultMetal() => new()
    {
        InstantOpenChancePercentAtMaxStrength = 60, CircleSpeed = 2.5, SuccessZoneSize = 0.085, SuccessZonePosition = 0.35,
    };

    private static DoorSettings DefaultMarked() => new()
    {
        InstantOpenChancePercentAtMaxStrength = 45, CircleSpeed = 4, SuccessZoneSize = 0.06, SuccessZonePosition = 0.12, SecondsBeforeCircleAppears = 0.3,
    };

    private static List<string> DefaultKeyIds() =>
    [
        "5780cf7f2459777de4559322", // Dorm room 314
        "5d80c60f86f77440373c4ece", // RB-BK
        "5d80c62a86f7744036212b3f", // RB-VO
        "5ede7a8229445733cb4c18e2", // RB-PKPM
        "62987dfc402c7f69bf010923", // Lighthouse (named "Substation marked key" here)
        "63a3a93f8a56922e82001f5d", // Abandoned factory
        "64ccc25f95763a1ae376e447", // Mysterious room
    ];
}
