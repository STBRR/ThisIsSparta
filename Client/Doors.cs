using System.Collections.Generic;
using EFT.Ballistics;
using EFT.Interactive;
using UnityEngine;

namespace ThisIsSparta.Client;

internal enum DoorKind
{
    Wooden,
    Metal,
    Marked,
}

internal class DoorProgress
{
    internal int Hits;
    internal float Roll; // decides how many hits this door needs
}

internal static class Doors
{
    private static readonly Dictionary<int, bool> MetalCache = new();

    private static readonly Dictionary<int, DoorProgress> Progress = new();

    internal static void Clear()
    {
        MetalCache.Clear();
        Progress.Clear();
    }

    /// <summary>Hits on a door are kept for the whole raid, also when you walk away in between.</summary>
    internal static DoorProgress GetProgress(Door door)
    {
        var id = door.GetInstanceID();
        if (!Progress.TryGetValue(id, out var progress))
        {
            Progress[id] = progress = new DoorProgress { Roll = Random.value };
        }

        return progress;
    }

    /// <summary>The settings for this door, or null when the kick should be left as the game has it.</summary>
    internal static DoorSettings Find(Door door, out DoorKind kind)
    {
        kind = DoorKind.Wooden;
        var settings = Settings.Current;

        // Doors no key opens have nothing behind them. Keycard doors never offer a kick while locked.
        if (settings == null || !settings.Enabled || door == null || door.DoorState != EDoorState.Locked || !door.Operatable
            || string.IsNullOrEmpty(door.KeyId) || door.TryCast<KeycardDoor>() != null)
        {
            return null;
        }

        kind = settings.MarkedRoomKeyIds.Contains(door.KeyId) ? DoorKind.Marked : IsMetal(door) ? DoorKind.Metal : DoorKind.Wooden;
        var found = kind switch
        {
            DoorKind.Marked => settings.MarkedRoomDoors,
            DoorKind.Metal => settings.MetalDoors,
            _ => settings.WoodenDoors,
        };
        return found.Enabled ? found : null;
    }

    /// <summary>Compares sizes, because a wooden door can still have a metal handle or lock.</summary>
    private static bool IsMetal(Door door)
    {
        var id = door.GetInstanceID();
        if (MetalCache.TryGetValue(id, out var metal))
        {
            return metal;
        }

        float metalSize = 0f, otherSize = 0f;
        foreach (var part in door.GetComponentsInChildren<BallisticCollider>(true))
        {
            var collider = part.GetComponent<Collider>();
            var size = 0.001f + (collider != null ? collider.bounds.size.sqrMagnitude : 0f);
            switch (part.TypeOfMaterial)
            {
                case MaterialType.MetalThin:
                case MaterialType.MetalThick:
                case MaterialType.MetalNoDecal:
                case MaterialType.GarbageMetal:
                case MaterialType.Grate:
                    metalSize += size;
                    break;
                default:
                    otherSize += size;
                    break;
            }
        }

        return MetalCache[id] = metalSize > otherSize;
    }
}
