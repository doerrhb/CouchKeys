using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace CouchKeys.Host;

/// <summary>
/// Sends hardware-style scan-code key events with SendInput. Scan codes (not virtual keys)
/// are used so DirectInput-based games see the key. Keys are reference-counted so two owners
/// never double-press a key or release one another still holds.
/// A key code is a Set 1 scan code; codes in the 0xE000 range are extended keys.
/// </summary>
internal sealed class KeyboardOutput
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventfExtendedKey = 0x0001;
    private const uint KeyEventfKeyUp = 0x0002;
    private const uint KeyEventfScanCode = 0x0008;
    private const ushort ExtendedPrefix = 0xE000;

    private readonly object _gate = new();
    private readonly Dictionary<ushort, int> _counts = new();

    /// <summary>Presses a key. Returns false if Windows rejected the event.</summary>
    public bool KeyDown(ushort code)
    {
        lock (_gate)
        {
            _counts.TryGetValue(code, out var count);
            if (count == 0 && !Send(code, keyUp: false))
            {
                return false;
            }

            _counts[code] = count + 1;
            return true;
        }
    }

    /// <summary>Releases one hold on a key. The key goes up when the last hold is released.</summary>
    public void KeyUp(ushort code)
    {
        lock (_gate)
        {
            if (!_counts.TryGetValue(code, out var count))
            {
                return;
            }

            if (count > 1)
            {
                _counts[code] = count - 1;
                return;
            }

            _counts.Remove(code);
            Send(code, keyUp: true);
        }
    }

    /// <summary>Releases every key this process is holding.</summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            foreach (var code in _counts.Keys)
            {
                Send(code, keyUp: true);
            }

            _counts.Clear();
        }
    }

    private static bool Send(ushort code, bool keyUp)
    {
        var isExtended = (code & 0xFF00) == ExtendedPrefix;
        var input = new INPUT
        {
            Type = InputKeyboard,
            Data = new InputUnion
            {
                Keyboard = new KEYBDINPUT
                {
                    Vk = 0,
                    Scan = (ushort)(code & 0xFF),
                    Flags = KeyEventfScanCode
                        | (isExtended ? KeyEventfExtendedKey : 0)
                        | (keyUp ? KeyEventfKeyUp : 0),
                },
            },
        };

        return SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) == 1;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] inputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT Mouse;
        [FieldOffset(0)] public KEYBDINPUT Keyboard;
        [FieldOffset(0)] public HARDWAREINPUT Hardware;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort Vk;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint Msg;
        public ushort ParamL;
        public ushort ParamH;
    }
}
