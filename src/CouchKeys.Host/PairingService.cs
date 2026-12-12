using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CouchKeys.Host;

/// <summary>
/// Pairs iPads with this PC. A six-digit code, shown on the PC for five minutes, authorizes one iPad
/// once. The iPad then keeps a random token for good: the PC stores only its SHA-256 hash, so the iPad
/// stays authorized across restarts until it is removed here. One PC can pair any number of iPads.
/// </summary>
internal sealed class PairingService
{
    /// <summary>Cookie that carries the device token on the iPad, next to its localStorage copy.</summary>
    public const string CookieName = "ck_device";

    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LastSeenSaveInterval = TimeSpan.FromMinutes(10);
    private const int MaxCodeAttempts = 5;
    private const int MaxNameLength = 40;

    private readonly object _gate = new();
    private readonly string _path;
    private readonly List<PairedDevice> _devices;
    private string? _code;
    private DateTime _codeExpiresUtc;
    private int _codeAttempts;

    public PairingService(string path)
    {
        _path = path;
        _devices = Load(path);
    }

    /// <summary>Raised when the paired device list or the active code changes. May run on any thread.</summary>
    public event Action? Changed;

    /// <summary>Snapshot of the paired devices, oldest first.</summary>
    public PairedDevice[] Devices
    {
        get
        {
            lock (_gate)
            {
                return _devices.Select(d => d.Clone()).OrderBy(d => d.PairedUtc).ToArray();
            }
        }
    }

    /// <summary>The code that can pair an iPad right now, or null if there is none.</summary>
    public PairingCode? ActiveCode
    {
        get
        {
            lock (_gate)
            {
                return CurrentCodeLocked();
            }
        }
    }

    /// <summary>Creates a new code, replacing any previous one.</summary>
    public PairingCode NewCode()
    {
        PairingCode code;
        lock (_gate)
        {
            _code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            _codeExpiresUtc = DateTime.UtcNow + CodeLifetime;
            _codeAttempts = 0;
            code = new PairingCode(_code, _codeExpiresUtc, MaxCodeAttempts);
        }

        Changed?.Invoke();
        return code;
    }

    /// <summary>Checks a code from an iPad. On success the device is stored and its new token is returned.</summary>
    public PairAttempt TryPair(string code, string? deviceName)
    {
        PairAttempt attempt;
        lock (_gate)
        {
            if (CurrentCodeLocked() is null)
            {
                return new PairAttempt(PairOutcome.NoCode, null, null, 0);
            }

            if (!SameText(code, _code!))
            {
                _codeAttempts++;
                if (_codeAttempts >= MaxCodeAttempts)
                {
                    _code = null;
                    attempt = new PairAttempt(PairOutcome.Locked, null, null, 0);
                }
                else
                {
                    attempt = new PairAttempt(PairOutcome.WrongCode, null, null, MaxCodeAttempts - _codeAttempts);
                }
            }
            else
            {
                // A code works once, so anyone who saw it cannot reuse it.
                _code = null;
                var token = NewToken();
                var now = DateTime.UtcNow;
                var device = new PairedDevice
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = CleanName(deviceName),
                    TokenHash = Hash(token),
                    PairedUtc = now,
                    LastSeenUtc = now,
                };
                _devices.Add(device);
                Save();
                attempt = new PairAttempt(PairOutcome.Paired, token, device.Name, MaxCodeAttempts);
            }
        }

        if (attempt.Outcome != PairOutcome.WrongCode)
        {
            Changed?.Invoke();
        }

        return attempt;
    }

    /// <summary>Returns the device that owns this token, or null. Refreshes its last-seen time now and then.</summary>
    public PairedDevice? Authorize(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128)
        {
            return null;
        }

        var hash = Hash(token);
        lock (_gate)
        {
            var device = _devices.FirstOrDefault(d => SameText(d.TokenHash, hash));
            if (device is null)
            {
                return null;
            }

            var now = DateTime.UtcNow;
            if (now - device.LastSeenUtc > LastSeenSaveInterval)
            {
                device.LastSeenUtc = now;
                Save();
            }

            return device.Clone();
        }
    }

    /// <summary>True while this device is still paired. Open connections check it on every message.</summary>
    public bool IsPaired(string deviceId)
    {
        lock (_gate)
        {
            return _devices.Any(d => d.Id == deviceId);
        }
    }

    /// <summary>Removes an iPad. Its token stops working at once, and its open connection closes on its next message.</summary>
    public bool Revoke(string deviceId)
    {
        lock (_gate)
        {
            if (_devices.RemoveAll(d => d.Id == deviceId) == 0)
            {
                return false;
            }

            Save();
        }

        Changed?.Invoke();
        return true;
    }

    private PairingCode? CurrentCodeLocked()
    {
        if (_code is null || DateTime.UtcNow >= _codeExpiresUtc)
        {
            _code = null;
            return null;
        }

        return new PairingCode(_code, _codeExpiresUtc, MaxCodeAttempts - _codeAttempts);
    }

    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static bool SameText(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    private static string CleanName(string? raw)
    {
        // Printable characters only, so a name cannot break the tray text or the file.
        var clean = new string(Array.FindAll((raw ?? string.Empty).ToCharArray(), c => !char.IsControl(c))).Trim();
        if (clean.Length > MaxNameLength)
        {
            clean = clean[..MaxNameLength].TrimEnd();
        }

        return clean.Length == 0 ? "iPad" : clean;
    }

    private static List<PairedDevice> Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var file = JsonSerializer.Deserialize<DeviceFile>(File.ReadAllText(path));
                if (file?.Devices is not null)
                {
                    return file.Devices.Where(d => !string.IsNullOrEmpty(d.Id) && !string.IsNullOrEmpty(d.TokenHash)).ToList();
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // An unreadable file means no devices. The next save replaces it.
        }

        return new List<PairedDevice>();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new DeviceFile { Devices = _devices }, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, _path, overwrite: true);
    }

    private sealed class DeviceFile
    {
        public List<PairedDevice> Devices { get; set; } = new();
    }
}

internal sealed class PairedDevice
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "iPad";
    public string TokenHash { get; set; } = "";
    public DateTime PairedUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }

    public PairedDevice Clone() => (PairedDevice)MemberwiseClone();
}

/// <summary>The active pairing code, with its expiry and the wrong guesses still allowed.</summary>
internal sealed record PairingCode(string Code, DateTime ExpiresUtc, int AttemptsLeft);

internal enum PairOutcome
{
    Paired,
    WrongCode,
    NoCode,
    Locked,
}

internal sealed record PairAttempt(PairOutcome Outcome, string? Token, string? DeviceName, int AttemptsLeft);
