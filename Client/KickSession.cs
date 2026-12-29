using System;
using EFT;
using EFT.Hideout;
using EFT.Interactive;
using UnityEngine;
using UnityEngine.UI;
using DoorMenu = EFT.InteractionContextHelper.__c__DisplayClass20_0;

namespace ThisIsSparta.Client;

/// <summary>Runs one gym prompt for one kick, then hands the result to the game's own kick.</summary>
public class KickSession : MonoBehaviour
{
    private const float MaxDrift = 0.7f;
    private const float HitDamage = 5f; // health lost in one frame; bleeding takes less than this
    private const float EndDelay = 0.2f; // how long the gym shows green or red
    private const float SearchInterval = 3f;

    // The game's input lock is a set of flags. A bit of our own can't release somebody else's lock.
    private const EIgnoreInputSource InputLock = (EIgnoreInputSource)(1 << 20);

    private static KickSession _instance;

    private GameObject _template;
    private Canvas _canvas;
    private float _nextSearch;

    private DoorMenu _menu;
    private Player _player;
    private Door _door;
    private DoorSettings _settings;
    private StrengthSettings _strength;
    private int _strengthLevel;
    private DoorKind _kind;
    private Vector3 _startPosition;
    private float _health;
    private float _circleAt;
    private float _timeout;
    private ShrinkingCircleQTE _circle;
    private Il2CppSystem.Threading.Tasks.Task<bool> _task;

    private bool _inputLocked;
    private float _unlockBy;

    private bool _replaying;
    private bool _hasResult;
    private bool _opens;

    public KickSession(IntPtr pointer) : base(pointer)
    {
    }

    private void Awake() => _instance = this;

    /// <summary>True when the prompt has taken over from the normal kick.</summary>
    internal static bool TryBegin(DoorMenu menu) => _instance != null && _instance.Begin(menu);

    internal static bool TakeResult(MovementContext context, WorldInteractiveObject target, out bool opens)
    {
        opens = false;
        var me = _instance;
        if (me == null || !me._hasResult || target == null || target.Pointer != me._door.Pointer || context.Pointer != me._player.MovementContext.Pointer)
        {
            return false;
        }

        me._hasResult = false;
        opens = me._opens;
        return true;
    }

    private bool Begin(DoorMenu menu)
    {
        if (_replaying)
        {
            return false;
        }

        if (_menu != null)
        {
            return true; // already kicking
        }

        var door = menu.door;
        var player = menu.owner?.Player;
        var settings = Doors.Find(door, out var kind);
        if (settings == null || player == null)
        {
            return false;
        }

        if (!FindTemplate())
        {
            Plugin.Log.LogError("The gym prompt is not available, kicking normally.");
            return false;
        }

        _ = Settings.Refresh(); // changes made in SIC reach the next kick

        _menu = menu;
        _player = player;
        _door = door;
        _kind = kind;
        _settings = settings;
        _strength = Settings.Current.Strength;
        _strengthLevel = player.Skills?.Strength?.SummaryLevel ?? 0; // as shown in the skills screen, stims included
        _startPosition = player.Position;
        _health = Health();
        _circleAt = Time.time + Clamp(settings.SecondsBeforeCircleAppears, 0f, 5f);
        GamePlayerOwner.SetIgnoreInput(true, InputLock);
        _inputLocked = true;
        return true;
    }

    private void Update()
    {
        try
        {
            if (_menu != null)
            {
                Step();
            }
            else if (_inputLocked)
            {
                // The click that hit the circle must not carry over into firing the gun.
                if (!Input.GetMouseButton(0) || Time.time > _unlockBy)
                {
                    UnlockInput();
                }
            }
            else if (_template == null && Time.time > _nextSearch)
            {
                _nextSearch = Time.time + SearchInterval;
                FindTemplate();
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError("The kick prompt failed: " + ex);
            End();
            UnlockInput();
        }
    }

    private void Step()
    {
        if (ShouldCancel())
        {
            End();
            return;
        }

        _player.Move(Vector2.zero); // the lock stops input from arriving, so a held key would keep walking

        if (_circle == null)
        {
            if (Time.time >= _circleAt)
            {
                var speed = (float)Odds.CircleSpeed(_settings, _strength, _strengthLevel);
                _timeout = Time.time + 3f / speed + 3f;
                _circle = Spawn();
                _task = _circle.StartAction(CreateEvent(_settings, speed));
            }

            return;
        }

        if (!_task.IsCompleted)
        {
            if (Time.time > _timeout)
            {
                throw new TimeoutException("the circle never finished");
            }

            return;
        }

        Kick(_task.IsCompletedSuccessfully && _task.Result);
    }

    private void Kick(bool hit)
    {
        var menu = _menu;
        End();
        if (_door.DoorState != EDoorState.Locked)
        {
            return; // somebody else opened it meanwhile
        }

        var progress = Doors.GetProgress(_door);
        var hitsBefore = progress.Hits;
        var needed = Odds.HitsNeeded(_settings, progress.Roll);
        var chance = Odds.InstantOpenChance(_settings, _strength, _strengthLevel);
        if (hit)
        {
            progress.Hits++;
        }

        _opens = hit && (progress.Hits >= needed || UnityEngine.Random.value * 100f < chance);
        Plugin.Log.LogInfo($"{_kind} door (key {_door.KeyId}): {(hit ? "hit" : "miss")}, {progress.Hits} of {needed} hits, {chance:0}% instant open chance at Strength {_strengthLevel}, {(_opens ? "opens" : "holds")}");
        _hasResult = true;
        _replaying = true;
        try
        {
            KickSync.Send(_player, _door, _opens);
            menu._GetAvailableActions_b__5();
        }
        finally
        {
            _replaying = false;
            if (_hasResult)
            {
                _hasResult = false;
                progress.Hits = hitsBefore;
                Plugin.Log.LogWarning("The game did not start the kick.");
            }
        }
    }

    private bool ShouldCancel()
    {
        if (_player == null || _door == null || _player.HealthController == null || !_player.HealthController.IsAlive)
        {
            return true;
        }

        var health = Health();
        var wasHit = _health - health > HitDamage;
        _health = health;
        return wasHit
            || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape)
            || _door.DoorState != EDoorState.Locked
            || (_player.Position - _startPosition).sqrMagnitude > MaxDrift * MaxDrift;
    }

    private float Health() => _player.HealthController.GetBodyPartHealth(EBodyPart.Common, false).Current;

    private void End()
    {
        _menu = null;
        _task = null;
        _unlockBy = Time.time + 1f;
        if (_circle != null)
        {
            Destroy(_circle.gameObject);
        }

        _circle = null;
    }

    private void UnlockInput()
    {
        _inputLocked = false;
        GamePlayerOwner.SetIgnoreInput(false, InputLock);
    }

    internal static QuickTimeEvent CreateEvent(DoorSettings settings, float speed) => new()
    {
        Type = EQteType.ShrinkingCircle,
        Position = new Vector2(0.5f, 0.25f),
        Speed = speed,
        SuccessRange = new Vector2(Clamp(settings.SuccessZonePosition, 0f, 0.9f), Clamp(settings.SuccessZoneSize, 0.005f, 0.8f)),
        Key = KeyCode.Mouse0,
        StartDelay = 0f,
        EndDelay = EndDelay,
    };

    private static float Clamp(double value, float min, float max) => Mathf.Clamp((float)value, min, max);

    internal ShrinkingCircleQTE Spawn()
    {
        if (_canvas == null)
        {
            var holder = new GameObject("ThisIsSparta");
            DontDestroyOnLoad(holder);
            _canvas = holder.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
        }

        var copy = Instantiate(_template, _canvas.transform, false);
        var rect = copy.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.25f);
        rect.anchoredPosition = Vector2.zero;
        copy.SetActive(true);
        return copy.GetComponent<ShrinkingCircleQTE>();
    }

    /// <summary>Keeps a copy of the gym's circle, since the hideout may be unloaded during a raid.</summary>
    internal bool FindTemplate()
    {
        if (_template != null)
        {
            return true;
        }

        foreach (var circle in Resources.FindObjectsOfTypeAll<ShrinkingCircleQTE>())
        {
            var holder = new GameObject("ThisIsSparta template");
            holder.SetActive(false); // the copy must not wake up in here
            DontDestroyOnLoad(holder);
            _template = Instantiate(circle.gameObject, holder.transform, false);
            Plugin.Log.LogInfo("Gym prompt found.");
            return true;
        }

        return false;
    }
}
