using System.Collections.Generic;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.Interactive;
#if FIKA
using Fika.Core.Main.Utils;
using Fika.Core.Modding;
using Fika.Core.Modding.Events;
using Fika.Core.Networking.LiteNetLib;
using Fika.Core.Networking.LiteNetLib.Utils;
#endif

namespace ThisIsSparta.Client;

/// <summary>
/// Co-op. Fika repeats a kick for the other players, but not whether it opens the door, so every PC would decide that for itself.
/// The mod doesn't need Fika, so only FikaNetwork may use its types.
/// </summary>
internal static class KickSync
{
    internal const string FikaId = "com.fika.core";

    // The next kick of each other player, by profile ID
    private static readonly Dictionary<string, (string DoorId, bool Opens)> Results = new();

    private static bool _installed;

    internal static void Init()
    {
        _installed = IL2CPPChainloader.Instance.Plugins.ContainsKey(FikaId);
        if (_installed)
        {
            FikaNetwork.Init();
        }
    }

    internal static void Clear() => Results.Clear();

    /// <summary>Has to come before the kick itself, so that the others know the result once they see it.</summary>
    internal static void Send(Player player, Door door, bool opens)
    {
        if (_installed)
        {
            FikaNetwork.Send(player.ProfileId, door.Id, opens);
        }
    }

    internal static void Receive(string profileId, string doorId, bool opens) => Results[profileId] = (doorId, opens);

    /// <summary>The result of another player's kick, if that player's PC sent one.</summary>
    internal static bool TakeResult(MovementContext context, WorldInteractiveObject target, out bool opens)
    {
        opens = false;
        var player = context._player;
        if (Results.Count == 0 || player == null || target == null || !Results.TryGetValue(player.ProfileId, out var result) || result.DoorId != target.Id)
        {
            return false;
        }

        Results.Remove(player.ProfileId);
        opens = result.Opens;
        return true;
    }
}

#if FIKA
internal static class FikaNetwork
{
    internal static void Init() =>
        FikaEventDispatcher.SubscribeEvent<FikaNetworkManagerCreatedEvent>(e => e.Manager.RegisterPacket<KickPacket>(Receive));

    internal static void Send(string profileId, string doorId, bool opens)
    {
        var packet = new KickPacket { ProfileId = profileId, DoorId = doorId, Opens = opens };
        FikaGlobals.NetworkManager?.SendData(ref packet, DeliveryMethod.ReliableOrdered, true);
    }

    private static void Receive(KickPacket packet)
    {
        Plugin.Log.LogInfo($"Another player's kick {(packet.Opens ? "opens" : "doesn't open")} door {packet.DoorId}");
        KickSync.Receive(packet.ProfileId, packet.DoorId, packet.Opens);
    }
}

internal struct KickPacket : INetSerializable
{
    public string ProfileId;
    public string DoorId;
    public bool Opens;

    public readonly void Serialize(NetDataWriter writer)
    {
        writer.Put(ProfileId);
        writer.Put(DoorId);
        writer.Put(Opens);
    }

    public void Deserialize(NetDataReader reader)
    {
        ProfileId = reader.GetString();
        DoorId = reader.GetString();
        Opens = reader.GetBool();
    }
}
#else
/// <summary>For a build without Fika.Core.dll, which doesn't sync kicks.</summary>
internal static class FikaNetwork
{
    internal static void Init() => Plugin.Log.LogWarning("This build doesn't sync kicks in Fika.");

    internal static void Send(string profileId, string doorId, bool opens)
    {
    }
}
#endif
