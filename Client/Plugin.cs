using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace ThisIsSparta.Client;

[BepInPlugin("com.socat.sparta", "ThisIsSparta", "1.0.0")]
[BepInDependency("com.sptushonka.core", BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(KickSync.FikaId, BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    internal static new ManualLogSource Log;

    public override void Load()
    {
        Log = base.Log;
        new GameStartedPatch().Enable();
        new DoorMenuPatch().Enable();
        new KickActionPatch().Enable();
        new KickResultPatch().Enable();
        AddComponent<KickSession>();
        KickSync.Init();
#if SELFTEST
        AddComponent<SelfTest>();
#endif
        Log.LogInfo("ThisIsSparta loaded.");
    }
}
