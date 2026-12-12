using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace CouchKeys.Host;

/// <summary>
/// State for one dashboard connection. The dashboard sends control IDs and pointer IDs only; the
/// Host looks up the action in the active profile. Every key press is recorded on a lease, so
/// pointer release, a profile change, a disconnect, a watchdog timeout or releaseAll always frees
/// exactly what the connection pressed.
/// </summary>
internal sealed class ControlSession
{
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    private const int MaxNameLength = 40;
    private const int TapPulseMs = 40;
    private const int SliderPulseMs = 30;
    private const int MaxSliderPulsesPerMove = 20;

    private readonly object _gate = new();
    private readonly KeyboardOutput _keys;
    private readonly HashSet<Lease> _leases = new();
    private readonly Dictionary<int, Lease> _pointers = new();
    private readonly Dictionary<string, Lease> _toggles = new(StringComparer.Ordinal);
    private GameProfile? _profile;
    private string? _pageId;

    public ControlSession(KeyboardOutput keys) => _keys = keys;

    /// <summary>The name the dashboard gave in its hello message, e.g. "Theater iPad".</summary>
    public string DeviceName { get; private set; } = "iPad";

    /// <summary>Raised when <see cref="DeviceName"/> changes.</summary>
    public event Action? NameChanged;

    /// <summary>Handles one JSON message from the dashboard. Returns a reply to send, or null.</summary>
    public string? Handle(string json)
    {
        ClientMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<ClientMessage>(json, ReadOptions);
        }
        catch (JsonException)
        {
            return Error("Malformed message.");
        }

        if (message is null || message.Type is null)
        {
            return Error("Missing message type.");
        }

        if (message.Type == "hello")
        {
            SetDeviceName(message.Name);
            return Reply(new { type = "helloAck", version = 2, keyboardId = GameProfile.KeyboardId });
        }

        lock (_gate)
        {
            switch (message.Type)
            {
                case "selectProfile":
                    return SelectProfile(message.ProfileId);
                case "controlDown":
                    return ControlDown(message);
                case "controlMove":
                    ControlMove(message);
                    return null;
                case "controlUp":
                    if (message.PointerId is int up && _pointers.TryGetValue(up, out var lease))
                    {
                        Release(lease);
                    }
                    return null;
                case "releaseAll":
                    ReleaseAll();
                    return null;
                case "heartbeat":
                    return null;
                default:
                    return Error($"Unknown message type '{message.Type}'.");
            }
        }
    }

    /// <summary>Releases every key this connection holds and stops every pending timer.</summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            foreach (var lease in _leases.ToArray())
            {
                Release(lease);
            }
        }
    }

    private string? SelectProfile(string? profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId))
        {
            return Error("Missing profileId.");
        }

        var profile = profileId == GameProfile.KeyboardId ? GameProfile.Keyboard : GameCatalog.Find(profileId)?.Profile;
        if (profile is null)
        {
            return Error($"Profile '{profileId}' was not found on the Host.");
        }

        ReleaseAll();
        _profile = profile;
        _pageId = profile.DefaultPageId;
        return Reply(new { type = "profileSelected", profileId = profile.Id, name = profile.Name, pageId = _pageId });
    }

    private string? ControlDown(ClientMessage message)
    {
        if (_profile is null || _pageId is null)
        {
            return Error("Select a profile first.");
        }

        if (message.Control is null || !_profile.Pages[_pageId].Controls.TryGetValue(message.Control, out var control))
        {
            return Error($"Unknown control '{message.Control}' on this page.");
        }

        if (!control.Enabled || control.Action is null)
        {
            return null;
        }

        // Toggles latch on the first press and release on the next, so they need no pointer.
        if (control.Action is KeyAction { Behavior: ControlBehavior.Toggle } toggle)
        {
            return ToggleKey(control.Id, toggle.Code);
        }

        if (message.PointerId is not int pointer)
        {
            return Error("Missing pointerId.");
        }

        if (_pointers.ContainsKey(pointer))
        {
            return null;
        }

        switch (control.Action)
        {
            case PageAction page:
                ReleaseAll();
                _pageId = page.PageId;
                return Reply(new { type = "pageSelected", pageId = _pageId });

            case KeyAction { Behavior: ControlBehavior.Tap } tap:
                return Tap(new[] { tap.Code });

            case KeyAction { Behavior: ControlBehavior.Repeat } repeat:
                return StartRepeat(pointer, repeat);

            case KeyAction hold:
                return Hold(pointer, new[] { hold.Code });

            case ChordAction { Behavior: ControlBehavior.Tap } chord:
                return Tap(chord.Modifiers.Append(chord.Code).ToArray());

            case ChordAction chord:
                return Hold(pointer, chord.Modifiers.Append(chord.Code).ToArray());

            case MacroAction macro:
                RunMacro(NewLease(), macro.Steps, 0);
                return null;

            case SliderAction slider:
                NewLease(pointer).Slider = slider;
                return null;

            default:
                return null;
        }
    }

    private void ControlMove(ClientMessage message)
    {
        if (message.PointerId is not int pointer || message.Delta is not double delta)
        {
            return;
        }

        if (!_pointers.TryGetValue(pointer, out var lease) || lease.Slider is not { } slider)
        {
            return;
        }

        lease.SliderRemainder += delta;
        var pulses = 0;
        while (Math.Abs(lease.SliderRemainder) >= slider.PixelsPerPulse && pulses < MaxSliderPulsesPerMove)
        {
            var increase = lease.SliderRemainder > 0;
            lease.SliderRemainder -= Math.Sign(lease.SliderRemainder) * slider.PixelsPerPulse;
            Pulse(lease, increase ? slider.IncreaseCode : slider.DecreaseCode, SliderPulseMs);
            pulses++;
        }

        // Drop the rest of a very large jump so it cannot queue up presses after the finger stops.
        if (pulses == MaxSliderPulsesPerMove)
        {
            lease.SliderRemainder = 0;
        }
    }

    private string? ToggleKey(string controlId, ushort code)
    {
        if (_toggles.TryGetValue(controlId, out var existing))
        {
            Release(existing);
            return null;
        }

        var lease = NewLease();
        lease.ToggleId = controlId;
        _toggles[controlId] = lease;
        return Press(lease, code) ? null : Rejected(lease);
    }

    private string? Tap(IReadOnlyList<ushort> codes)
    {
        var lease = NewLease();
        foreach (var code in codes)
        {
            if (!Press(lease, code))
            {
                return Rejected(lease);
            }
        }

        After(lease, TapPulseMs, () => Release(lease));
        return null;
    }

    private string? Hold(int pointer, IReadOnlyList<ushort> codes)
    {
        var lease = NewLease(pointer);
        foreach (var code in codes)
        {
            if (!Press(lease, code))
            {
                return Rejected(lease);
            }
        }

        return null;
    }

    private string? StartRepeat(int pointer, KeyAction repeat)
    {
        var lease = NewLease(pointer);
        var pulseMs = Math.Clamp(repeat.RepeatIntervalMs / 2, 5, TapPulseMs);

        // Press once immediately, then repeat after the initial delay while the finger stays down.
        // With no delay, the first repeat comes one interval after the press.
        Pulse(lease, repeat.Code, pulseMs);
        if (lease.Keys.Count == 0)
        {
            return Rejected(lease);
        }

        var firstRepeatMs = repeat.RepeatDelayMs > 0 ? repeat.RepeatDelayMs : repeat.RepeatIntervalMs;
        Every(lease, firstRepeatMs, repeat.RepeatIntervalMs, () => Pulse(lease, repeat.Code, pulseMs));
        return null;
    }

    private void RunMacro(Lease lease, IReadOnlyList<MacroStep> steps, int index)
    {
        while (!lease.Released && index < steps.Count)
        {
            var step = steps[index++];
            switch (step.Op)
            {
                case MacroOp.Down:
                    if (!Press(lease, step.Code))
                    {
                        Release(lease);
                        return;
                    }
                    break;

                case MacroOp.Up:
                    Free(lease, step.Code);
                    break;

                case MacroOp.Delay when step.Ms > 0:
                    var next = index;
                    After(lease, step.Ms, () => RunMacro(lease, steps, next));
                    return;
            }
        }

        Release(lease);
    }

    private Lease NewLease(int? pointer = null)
    {
        var lease = new Lease();
        _leases.Add(lease);
        if (pointer is int id)
        {
            lease.Pointer = id;
            _pointers[id] = lease;
        }

        return lease;
    }

    private bool Press(Lease lease, ushort code)
    {
        if (!_keys.KeyDown(code))
        {
            return false;
        }

        lease.Keys.Add(code);
        return true;
    }

    private void Free(Lease lease, ushort code)
    {
        var index = lease.Keys.LastIndexOf(code);
        if (index < 0)
        {
            return;
        }

        lease.Keys.RemoveAt(index);
        _keys.KeyUp(code);
    }

    private void Pulse(Lease lease, ushort code, int ms)
    {
        if (Press(lease, code))
        {
            After(lease, ms, () => Free(lease, code));
        }
    }

    /// <summary>Runs an action once after a delay, unless the lease is released first.</summary>
    private void After(Lease lease, int ms, Action action)
    {
        // The timer runs under _gate, and this method is only called under _gate, so the
        // callback cannot read 'timer' before it is assigned.
        Timer? timer = null;
        timer = new Timer(_ =>
        {
            lock (_gate)
            {
                if (lease.Released || timer is null || !lease.Timers.Remove(timer))
                {
                    return;
                }

                timer.Dispose();
                action();
            }
        }, null, ms, Timeout.Infinite);
        lease.Timers.Add(timer);
    }

    private void Every(Lease lease, int dueMs, int periodMs, Action action)
    {
        var timer = new Timer(_ =>
        {
            lock (_gate)
            {
                if (!lease.Released)
                {
                    action();
                }
            }
        }, null, dueMs, periodMs);
        lease.Timers.Add(timer);
    }

    private void Release(Lease lease)
    {
        if (lease.Released)
        {
            return;
        }

        lease.Released = true;
        _leases.Remove(lease);

        if (lease.Pointer is int pointer && _pointers.TryGetValue(pointer, out var owner) && owner == lease)
        {
            _pointers.Remove(pointer);
        }

        if (lease.ToggleId is string toggleId && _toggles.TryGetValue(toggleId, out var toggle) && toggle == lease)
        {
            _toggles.Remove(toggleId);
        }

        foreach (var timer in lease.Timers)
        {
            timer.Dispose();
        }

        lease.Timers.Clear();

        for (var i = lease.Keys.Count - 1; i >= 0; i--)
        {
            _keys.KeyUp(lease.Keys[i]);
        }

        lease.Keys.Clear();
    }

    private string Rejected(Lease lease)
    {
        Release(lease);
        return Error("Windows rejected the key event. A game running as administrator needs CouchKeys Host to run as administrator too.");
    }

    private void SetDeviceName(string? raw)
    {
        // Keep printable characters only, so a name cannot break the tray text or the log.
        var clean = new string(Array.FindAll((raw ?? string.Empty).ToCharArray(), c => !char.IsControl(c))).Trim();
        if (clean.Length > MaxNameLength)
        {
            clean = clean[..MaxNameLength].TrimEnd();
        }

        if (clean.Length == 0 || clean == DeviceName)
        {
            return;
        }

        DeviceName = clean;
        NameChanged?.Invoke();
    }

    private static string Error(string message) => Reply(new { type = "error", message });

    private static string Reply(object payload) => JsonSerializer.Serialize(payload);

    /// <summary>Keys and timers that one press or pointer owns.</summary>
    private sealed class Lease
    {
        public readonly List<ushort> Keys = new();
        public readonly List<Timer> Timers = new();
        public int? Pointer;
        public string? ToggleId;
        public SliderAction? Slider;
        public double SliderRemainder;
        public bool Released;
    }

    private sealed class ClientMessage
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("profileId")]
        public string? ProfileId { get; set; }

        [JsonPropertyName("control")]
        public string? Control { get; set; }

        [JsonPropertyName("pointerId")]
        public int? PointerId { get; set; }

        [JsonPropertyName("delta")]
        public double? Delta { get; set; }
    }
}
