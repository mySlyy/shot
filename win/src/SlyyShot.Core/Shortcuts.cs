using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace SlyyShot.Core;

/// <summary>Modifier flags, values as RegisterHotKey's fsModifiers (MOD_ALT 1, MOD_CONTROL 2, MOD_SHIFT 4, MOD_WIN 8).</summary>
[Flags]
public enum Mods { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

/// <summary>A key combination: Windows virtual-key code + modifiers (spec SC-07; not portable to the Mac).</summary>
public sealed record Shortcut(
    [property: JsonPropertyName("vk")] int Vk,
    [property: JsonPropertyName("mods")] Mods Mods)
{
    public const int VkF1 = 0x70, VkF24 = 0x87, VkSpace = 0x20, VkBack = 0x08, VkDelete = 0x2E, VkEscape = 0x1B;

    public bool IsFunctionKey => Vk >= VkF1 && Vk <= VkF24;

    /// <summary>SC-10: needs Ctrl or Alt (Win key is reserved by Windows), or an F-key alone.</summary>
    public bool IsValid => (Mods & (Mods.Ctrl | Mods.Alt)) != 0 || IsFunctionKey;

    /// <summary>SC-15: "Ctrl+Alt+Shift+Key".</summary>
    public string Display
    {
        get
        {
            var parts = new List<string>();
            if (Mods.HasFlag(Mods.Ctrl)) parts.Add("Ctrl");
            if (Mods.HasFlag(Mods.Alt)) parts.Add("Alt");
            if (Mods.HasFlag(Mods.Shift)) parts.Add("Shift");
            if (Mods.HasFlag(Mods.Win)) parts.Add("Win");
            parts.Add(KeyName(Vk));
            return string.Join("+", parts);
        }
    }

    public static string KeyName(int vk) => vk switch
    {
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),              // 0-9
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),              // A-Z
        >= VkF1 and <= VkF24 => "F" + (vk - VkF1 + 1),
        >= 0x60 and <= 0x69 => "Num" + (vk - 0x60),
        VkSpace => "Space", 0x0D => "Enter", 0x09 => "Tab", VkBack => "Backspace", VkDelete => "Delete",
        0x25 => "Left", 0x26 => "Up", 0x27 => "Right", 0x28 => "Down",
        0x24 => "Home", 0x23 => "End", 0x21 => "PageUp", 0x22 => "PageDown", 0x2D => "Insert", 0x2C => "PrintScreen",
        0xBA => ";", 0xBB => "=", 0xBC => ",", 0xBD => "-", 0xBE => ".", 0xBF => "/", 0xC0 => "`",
        0xDB => "[", 0xDC => "\\", 0xDD => "]", 0xDE => "'",
        _ => "#" + vk,
    };
}

/// <summary>Global shortcut actions (spec SC-01..06); values are also the RegisterHotKey ids.</summary>
public enum ShortcutAction { Area = 1, Window = 2, Screen = 3, EditLast = 4, BringToFront = 5, OpenAll = 6 }

public static class ShortcutDefaults
{
    /// <summary>User-mappable actions in menu order (Edit Last Shot is fixed).</summary>
    public static readonly ShortcutAction[] Mappable =
        { ShortcutAction.Area, ShortcutAction.Window, ShortcutAction.Screen, ShortcutAction.BringToFront, ShortcutAction.OpenAll };

    public static string Title(ShortcutAction a) => a switch
    {
        ShortcutAction.Area => "Capture Area",
        ShortcutAction.Window => "Capture Window",
        ShortcutAction.Screen => "Capture Screen",
        ShortcutAction.EditLast => "Edit Last Shot",
        ShortcutAction.BringToFront => "Bring Shots to Front",
        ShortcutAction.OpenAll => "Open All Shots in Editor",
        _ => a.ToString(),
    };

    /// <summary>Mac ⌘ becomes Ctrl, ⌥ Alt, ⌃ Ctrl (spec 003).</summary>
    public static Shortcut Default(ShortcutAction a) => a switch
    {
        ShortcutAction.Area => new('5', Mods.Ctrl | Mods.Shift),
        ShortcutAction.Window => new('4', Mods.Ctrl | Mods.Shift),
        ShortcutAction.Screen => new('3', Mods.Ctrl | Mods.Shift),
        ShortcutAction.EditLast => new('E', Mods.Ctrl | Mods.Shift),
        ShortcutAction.BringToFront => new('F', Mods.Ctrl | Mods.Shift),
        ShortcutAction.OpenAll => new('O', Mods.Ctrl | Mods.Alt | Mods.Shift),
        _ => throw new ArgumentOutOfRangeException(nameof(a)),
    };

    /// <summary>SC-12: the other action (title) already using these keys, given each action's current shortcut.</summary>
    public static string? Conflict(Shortcut s, ShortcutAction excluding, Func<ShortcutAction, Shortcut?> current)
    {
        if (s == Default(ShortcutAction.EditLast)) return Title(ShortcutAction.EditLast);
        foreach (var a in Mappable)
            if (a != excluding && current(a) == s) return Title(a);
        return null;
    }
}
