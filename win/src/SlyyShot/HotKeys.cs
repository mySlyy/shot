using System;
using System.Collections.Generic;
using System.Linq;
using SlyyShot.Core;

namespace SlyyShot;

/// <summary>
/// Global hotkeys via RegisterHotKey (spec 003), one per action id. Registering an id again replaces it.
/// Suspended while a shortcut is being recorded, so the keys reach the recorder (SC-11).
/// </summary>
internal sealed class HotKeys
{
    private readonly MessageWindow window;
    private readonly Dictionary<int, Shortcut> specs = new();
    private readonly HashSet<int> active = new();
    private bool suspended;

    public event Action<ShortcutAction>? Pressed;

    public HotKeys(MessageWindow window)
    {
        this.window = window;
        window.HotKey += id => { if (Enum.IsDefined(typeof(ShortcutAction), id)) Pressed?.Invoke((ShortcutAction)id); };
    }

    /// <summary>False if Windows refused the combination (taken by another app).</summary>
    public bool Register(ShortcutAction action, Shortcut s)
    {
        Unregister(action);
        specs[(int)action] = s;
        return suspended || Activate((int)action);
    }

    public void Unregister(ShortcutAction action)
    {
        var id = (int)action;
        if (active.Remove(id)) Native.UnregisterHotKey(window.Handle, id);
        specs.Remove(id);
    }

    public void Suspend()
    {
        if (suspended) return;
        suspended = true;
        foreach (var id in active) Native.UnregisterHotKey(window.Handle, id);
        active.Clear();
    }

    public void Resume()
    {
        if (!suspended) return;
        suspended = false;
        foreach (var id in specs.Keys.ToList()) Activate(id);
    }

    private bool Activate(int id)
    {
        if (!specs.TryGetValue(id, out var s)) return false;
        if (!Native.RegisterHotKey(window.Handle, id, (uint)s.Mods | Native.MOD_NOREPEAT, (uint)s.Vk))
        {
            Log.Info($"hotkey {id} ({s.Display}) not registered; taken by another app?");
            return false;
        }
        active.Add(id);
        return true;
    }
}

/// <summary>Mappable shortcuts: settings + registration + validation (spec SC-07..SC-13).</summary>
internal static class ShortcutRegistry
{
    public static HotKeys? Keys;

    public static void ApplyAll()
    {
        foreach (var a in ShortcutDefaults.Mappable) Apply(a);
        Keys?.Register(ShortcutAction.EditLast, ShortcutDefaults.Default(ShortcutAction.EditLast));
    }

    /// <summary>(Re)registers the action's current shortcut; false if Windows refused it.</summary>
    public static bool Apply(ShortcutAction a)
    {
        if (Keys is null) return false;
        var s = Settings.Data.ShortcutFor(a);
        if (s is null) { Keys.Unregister(a); return true; }
        return Keys.Register(a, s);
    }

    public enum Result { Saved, Conflict, Taken }

    /// <summary>Validates, stores and registers (null = remove). Keeps the old shortcut on failure.</summary>
    public static (Result Result, string? Other) Change(ShortcutAction a, Shortcut? s) => Store(a, s, removeKey: false);

    /// <summary>Back to the default, unless another action took those keys meanwhile.</summary>
    public static (Result Result, string? Other) Reset(ShortcutAction a) => Store(a, ShortcutDefaults.Default(a), removeKey: true);

    private static (Result, string?) Store(ShortcutAction a, Shortcut? s, bool removeKey)
    {
        if (s is not null && ShortcutDefaults.Conflict(s, a, Settings.Data.ShortcutFor) is { } other) return (Result.Conflict, other);
        var key = a.ToString();
        var had = Settings.Data.Shortcuts.TryGetValue(key, out var before);
        if (removeKey) Settings.Data.Shortcuts.Remove(key); else Settings.Data.Shortcuts[key] = s;
        if (!Apply(a))
        {
            if (had) Settings.Data.Shortcuts[key] = before; else Settings.Data.Shortcuts.Remove(key);
            Apply(a);
            return (Result.Taken, null);
        }
        Settings.Save();
        return (Result.Saved, null);
    }
}
