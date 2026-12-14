using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace SnapM3.Models;

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0x0000,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008,
}

public sealed class HotkeyBinding : IEquatable<HotkeyBinding>
{
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.Alt;

    /// <summary>
    /// Win32 Virtual-Key code (e.g. 0x41 for 'A', 0x70 for F1, 0x2C for PrintScreen).
    /// </summary>
    public uint VirtualKey { get; set; } = 0x41; // 'A'

    public static HotkeyBinding Default => new()
    {
        Modifiers = HotkeyModifiers.Alt,
        VirtualKey = (uint)KeyInterop.VirtualKeyFromKey(Key.A)
    };

    public static HotkeyBinding DefaultColorPick => new()
    {
        Modifiers = HotkeyModifiers.None,
        VirtualKey = (uint)KeyInterop.VirtualKeyFromKey(Key.C)
    };

    [JsonIgnore]
    public Key WpfKey => KeyInterop.KeyFromVirtualKey((int)VirtualKey);

    public static HotkeyBinding FromWpf(ModifierKeys modifiers, Key key)
    {
        var actualKey = key == Key.System ? Key.None : key;
        var mod = HotkeyModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Control)) mod |= HotkeyModifiers.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) mod |= HotkeyModifiers.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) mod |= HotkeyModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) mod |= HotkeyModifiers.Win;

        return new HotkeyBinding
        {
            Modifiers = mod,
            VirtualKey = (uint)KeyInterop.VirtualKeyFromKey(actualKey)
        };
    }

    public static bool IsModifierOnlyKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or
        Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or
        Key.LWin or Key.RWin or
        Key.System or Key.None;

    public static bool IsAllowedWithoutModifiers(Key key) => key is
        Key.Snapshot or
        (>= Key.F1 and <= Key.F24) or
        Key.Pause or Key.Scroll or Key.Insert;

    public bool IsValid()
    {
        if (!IsValidOverlayKey()) return false;
        var wpfKey = WpfKey;
        if (Modifiers == HotkeyModifiers.None && !IsAllowedWithoutModifiers(wpfKey)) return false;
        return true;
    }

    public bool IsValidOverlayKey()
    {
        if (VirtualKey == 0) return false;
        var wpfKey = WpfKey;
        if (IsModifierOnlyKey(wpfKey)) return false;
        if (wpfKey == Key.Escape) return false;
        return true;
    }

    public bool Matches(ModifierKeys modifiers, Key key)
    {
        var actualKey = key == Key.System ? Key.None : key;
        if (IsModifierOnlyKey(actualKey)) return false;
        var pressed = FromWpf(modifiers, actualKey);
        return Equals(pressed);
    }

    public IReadOnlyList<string> GetKeyTokens()
    {
        var tokens = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) tokens.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) tokens.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) tokens.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) tokens.Add("Win");

        if (VirtualKey != 0)
        {
            tokens.Add(FormatKeyName(WpfKey));
        }

        return tokens;
    }

    public string ToDisplayString() => string.Join(" + ", GetKeyTokens());

    public static string FormatKeyName(Key key) => key switch
    {
        Key.Snapshot => "PrtSc",
        Key.D0 => "0",
        Key.D1 => "1",
        Key.D2 => "2",
        Key.D3 => "3",
        Key.D4 => "4",
        Key.D5 => "5",
        Key.D6 => "6",
        Key.D7 => "7",
        Key.D8 => "8",
        Key.D9 => "9",
        Key.OemTilde => "`",
        Key.OemMinus => "-",
        Key.OemPlus => "=",
        Key.OemOpenBrackets => "[",
        Key.OemCloseBrackets => "]",
        Key.OemPipe => "\\",
        Key.OemSemicolon => ";",
        Key.OemQuotes => "'",
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemQuestion => "/",
        Key.Space => "Space",
        Key.Return => "Enter",
        Key.Back => "Backspace",
        Key.Delete => "Del",
        Key.Insert => "Ins",
        Key.PageUp => "PgUp",
        Key.PageDown => "PgDn",
        _ => key.ToString()
    };

    public bool Equals(HotkeyBinding? other) =>
        other is not null && Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;

    public override bool Equals(object? obj) => Equals(obj as HotkeyBinding);

    public override int GetHashCode() => HashCode.Combine(Modifiers, VirtualKey);

    public HotkeyBinding Clone() => new() { Modifiers = Modifiers, VirtualKey = VirtualKey };
}
