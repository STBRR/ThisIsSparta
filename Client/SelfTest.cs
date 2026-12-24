#if SELFTEST
using System;
using System.Collections;
using System.Diagnostics;
using System.Runtime.InteropServices;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using EFT;
using EFT.Hideout;
using UnityEngine;

namespace ThisIsSparta.Client;

/// <summary>Test builds only: plays each prompt once with a well timed click, once without, and takes pictures.</summary>
public class SelfTest : MonoBehaviour
{


    private bool _started;

    public SelfTest(IntPtr pointer) : base(pointer) { }

    private void Update()
    {
        if (_started) return;
        var session = GetComponent<KickSession>();
        if (session == null || Time.time < 15f || !session.FindTemplate()) return;
        _started = true;
        Plugin.Log.LogInfo($"SELFTEST template at {Time.time:0}s");
        StartCoroutine(Run(session).WrapToIl2Cpp());
    }

    // Where this game build (1.3.5.1) caches its native Input.GetKeyDown.
    private const int GetKeyDownSlot = 0x7601D10;
    private static bool _press;

    private delegate byte KeyDown(int key);
    private static byte FakeKeyDown(int key) => (byte)(_press && key == (int)KeyCode.Mouse0 ? 1 : 0);

    private static unsafe IntPtr SwapKeyDown(IntPtr replacement)
    {
        IntPtr module = IntPtr.Zero;
        foreach (ProcessModule m in Process.GetCurrentProcess().Modules)
            if (m.ModuleName == "GameAssembly.dll") module = m.BaseAddress;
        var slot = (IntPtr*)(module + GetKeyDownSlot);
        var old = *slot;
        *slot = replacement;
        return old;
    }

    private static readonly KeyDown Kept = FakeKeyDown;
    private static IntPtr Fake() => Marshal.GetFunctionPointerForDelegate(Kept);

    private IEnumerator Run(KickSession session)
    {
        var refresh = Settings.Refresh();
        while (!refresh.IsCompleted) yield return null;
        var s = Settings.Current;
        Plugin.Log.LogInfo("SELFTEST settings " + System.Text.Json.JsonSerializer.Serialize(s));

        yield return new WaitForSeconds(6f); // let the menu finish loading
        var bit = (EIgnoreInputSource)(1 << 20);
        var before = GamePlayerOwner.IgnoreInput;
        GamePlayerOwner.SetIgnoreInput(true, bit);
        var during = GamePlayerOwner.IgnoreInput;
        GamePlayerOwner.SetIgnoreInput(false, bit);
        Plugin.Log.LogInfo($"SELFTEST input lock before={before} during={during} after={GamePlayerOwner.IgnoreInput}");

        var all = new[] { ("wooden", s.WoodenDoors), ("metal", s.MetalDoors), ("marked", s.MarkedRoomDoors) };
        foreach (var (name, settings) in all)
        {
            foreach (var click in new[] { true, false })
            {
                _press = false;
                Input.GetKeyDown(KeyCode.F15); // makes sure the slot is filled
                var old = SwapKeyDown(Fake());
                var circle = session.Spawn();
                var start = Time.time;
                var task = circle.StartAction(KickSession.CreateEvent(settings, (float)settings.CircleSpeed));
                var clicked = false;
                var shot = false;
                while (!task.IsCompleted && Time.time - start < 8f)
                {
                    var scale = circle._dynamicCircleOuterBorder.localScale.x;
                    if (!shot && (clicked || (!click && Time.time - start > 0.35f)))
                    {
                        shot = true;
                        ScreenCapture.CaptureScreenshot($"{Environment.GetEnvironmentVariable("DKQ_OUT")}/{name}-{(click ? "hit" : "miss")}.png");
                    }

                    var middle = (circle._successStartScale + circle._successEndScale) / 2;
                    if (click && !clicked && scale <= middle + 0.01)
                    {
                        clicked = true;
                        _press = true;
                        Plugin.Log.LogInfo($"SELFTEST click at scale {scale:0.000}, zone {circle._successEndScale:0.000}-{circle._successStartScale:0.000}");
                    }

                    yield return null;
                }

                SwapKeyDown(old);
                Plugin.Log.LogInfo($"SELFTEST {name} click={clicked} done={task.IsCompleted} result={(task.IsCompleted ? task.Result.ToString() : "-")} in {Time.time - start:0.00}s min={circle._minScale}");
                Destroy(circle.gameObject);
                yield return new WaitForSeconds(0.5f);
            }
        }

        Plugin.Log.LogInfo("SELFTEST finished");
    }
}
#endif
