using System;
using System.Reflection;
using EFT;
using EFT.Interactive;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using DoorMenu = EFT.InteractionContextHelper.__c__DisplayClass20_0;

namespace ThisIsSparta.Client;

internal class GameStartedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(GameWorld), nameof(GameWorld.OnGameStarted));

    [PatchPostfix]
    private static void Postfix()
    {
        Doors.Clear();
        KickSync.Clear();
        _ = Settings.Refresh();
    }
}

/// <summary>The game greys the kick out on some doors, so allow it before the menu is built.</summary>
internal class DoorMenuPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(InteractionContextHelper), nameof(InteractionContextHelper.GetAvailableActions), new[] { typeof(GamePlayerOwner), typeof(Door) });

    [PatchPrefix]
    private static void Prefix(Door door)
    {
        try
        {
            if (door != null && !door.CanInteractWithBreach && Doors.Find(door, out _) != null)
            {
                door.CanInteractWithBreach = true;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError("Preparing the door menu failed: " + ex);
        }
    }
}

/// <summary>What the kick entry in the door menu runs.</summary>
internal class KickActionPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(DoorMenu), nameof(DoorMenu._GetAvailableActions_b__5));

    [PatchPrefix]
    private static bool Prefix(DoorMenu __instance)
    {
        try
        {
            return !KickSession.TryBegin(__instance);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError("Starting the prompt failed, kicking normally: " + ex);
            return true;
        }
    }
}

/// <summary>
/// The game decides here whether a kick will work, then plays the matching animation.
/// Door.BreachSuccessRoll looks like the place, but it is inlined, so patching it does nothing.
/// </summary>
internal class KickResultPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.StartDoorBreak));

    [PatchPostfix]
    private static void Postfix(MovementContext __instance, WorldInteractiveObject interactive)
    {
        try
        {
            if (KickSession.TakeResult(__instance, interactive, out var opens) || KickSync.TakeResult(__instance, interactive, out opens))
            {
                __instance.NextBreachResult = opens;
                __instance.PlayerAnimatorSetKickSucceed(opens);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError("Setting the kick result failed: " + ex);
        }
    }
}
