using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using SPTushonka.Common.Http;

namespace ThisIsSparta.Client;

// Must match the server's KickConfig.
internal class DoorSettings
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
    [JsonPropertyName("hitsToOpenMin")] public int HitsToOpenMin { get; set; }
    [JsonPropertyName("hitsToOpenMax")] public int HitsToOpenMax { get; set; }
    [JsonPropertyName("instantOpenChancePercent")] public double InstantOpenChancePercent { get; set; }
    [JsonPropertyName("instantOpenChancePercentAtMaxStrength")] public double InstantOpenChancePercentAtMaxStrength { get; set; }
    [JsonPropertyName("circleSpeed")] public double CircleSpeed { get; set; }
    [JsonPropertyName("successZoneSize")] public double SuccessZoneSize { get; set; }
    [JsonPropertyName("successZonePosition")] public double SuccessZonePosition { get; set; }
    [JsonPropertyName("secondsBeforeCircleAppears")] public double SecondsBeforeCircleAppears { get; set; }
}

internal class StrengthSettings
{
    [JsonPropertyName("affectsOpenChance")] public bool AffectsOpenChance { get; set; }
    [JsonPropertyName("affectsCircleSpeed")] public bool AffectsCircleSpeed { get; set; }
    [JsonPropertyName("circleSlowdownPercentAtMaxStrength")] public double CircleSlowdownPercentAtMaxStrength { get; set; }
}

internal class Settings
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
    [JsonPropertyName("strength")] public StrengthSettings Strength { get; set; }
    [JsonPropertyName("woodenDoors")] public DoorSettings WoodenDoors { get; set; }
    [JsonPropertyName("metalDoors")] public DoorSettings MetalDoors { get; set; }
    [JsonPropertyName("markedRoomDoors")] public DoorSettings MarkedRoomDoors { get; set; }
    [JsonPropertyName("markedRoomKeyIds")] public List<string> MarkedRoomKeyIds { get; set; }

    /// <summary>Null until the server has answered; kicking is then left as the game has it.</summary>
    internal static volatile Settings Current;

    /// <summary>Runs in the background so a kick never waits on the server.</summary>
    internal static async Task Refresh()
    {
        try
        {
            var json = await RequestHandler.GetJsonAsync("/thisissparta/config").ConfigureAwait(false);
            var settings = JsonSerializer.Deserialize<Settings>(json);
            if (settings?.Strength == null || settings.WoodenDoors == null || settings.MetalDoors == null || settings.MarkedRoomDoors == null)
            {
                throw new FormatException("unexpected answer: " + json);
            }

            settings.MarkedRoomKeyIds ??= new List<string>();
            Current = settings;
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError("Getting the settings failed. Is the server half installed? " + ex.Message);
        }
    }
}
