using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using SlyyShot.Core;
using SlyyShot.Editor;
using WF = System.Windows.Forms;

namespace SlyyShot;

/// <summary>Tray icon, menu, global shortcuts, update timers, one-time prompts (spec 001). The Mac app's AppDelegate.</summary>
internal static class AppController
{
    private static WF.NotifyIcon? tray;
    private static MessageWindow? messages;
    private static readonly Shooter Shooter = new();
    private static readonly Updater Updater = new();
    private static DispatcherTimer? updateTimer;

    public static void Start(string[] files)
    {
        Settings.Load();
        Updater.CleanUp();
        LaunchAtLogin.ApplyDefault();

        messages = new MessageWindow();
        messages.FilesReceived += OpenFiles;
        var keys = new HotKeys(messages);
        keys.Pressed += Perform;
        ShortcutRegistry.Keys = keys;
        ShortcutRegistry.ApplyAll();

        EditorWindow.Renamed += Shooter.FileRenamed;
        EditorWindow.Deleted += Shooter.FileDeleted;

        tray = new WF.NotifyIcon { Icon = TrayIcon.Create(), Text = "Slyy Shot", Visible = true, ContextMenuStrip = new WF.ContextMenuStrip() };
        tray.ContextMenuStrip.Opening += (_, e) => { BuildMenu(tray.ContextMenuStrip); e.Cancel = false; };
        // Left click opens the menu too (menu bar app behaviour).
        tray.MouseUp += (_, e) =>
        {
            if (e.Button != WF.MouseButtons.Left) return;
            typeof(WF.NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(tray, null);
        };
        SystemEvents.UserPreferenceChanged += (_, _) => { if (tray is not null) tray.Icon = TrayIcon.Create(); }; // light/dark taskbar

        OpenFiles(files);

        // UPD-02: 10 s after start, then every 6 h, if enabled.
        var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        first.Tick += (_, _) => { first.Stop(); if (Settings.Data.AutoUpdate) Updater.Check(false); };
        first.Start();
        updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        updateTimer.Tick += (_, _) => { if (Settings.Data.AutoUpdate) Updater.Check(false); };
        updateTimer.Start();

        var hints = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        hints.Tick += (_, _) => { hints.Stop(); OfferInstallerCleanup(); OfferShortcutsHint(); };
        hints.Start();
    }

    public static void Stop()
    {
        if (tray is not null) { tray.Visible = false; tray.Dispose(); }
        messages?.Dispose();
    }

    private static void OpenFiles(string[] files)
    {
        foreach (var f in files.Where(File.Exists)) EditorWindow.Open(f); // APP-03
    }

    private static void Perform(ShortcutAction a) => Perform(a, 0);

    private static void Perform(ShortcutAction a, int delayMs)
    {
        switch (a)
        {
            case ShortcutAction.Area: Shooter.Capture(CaptureMode.Area, delayMs); break;
            case ShortcutAction.Window: Shooter.Capture(CaptureMode.Window, delayMs); break;
            case ShortcutAction.Screen: Shooter.Capture(CaptureMode.Screen, delayMs); break;
            case ShortcutAction.EditLast: Shooter.EditLast(); break;
            case ShortcutAction.BringToFront: EditorWindow.BringAllToFront(); break;
            case ShortcutAction.OpenAll: EditorWindow.OpenAllInFolder(); break;
        }
    }

    /// <summary>Menu rebuilt on every open (MENU-01..15); shortcut texts follow the current mapping.</summary>
    private static void BuildMenu(WF.ContextMenuStrip menu)
    {
        menu.Items.Clear();
        WF.ToolStripMenuItem Item(string title, Action action, bool enabled = true, string? keys = null, bool? check = null)
        {
            var i = new WF.ToolStripMenuItem(title) { Enabled = enabled, ShortcutKeyDisplayString = keys };
            if (check is { } c) i.Checked = c;
            // Run after the menu has closed, so dialogs and captures do not fight with it.
            i.Click += (_, _) => Application.Current.Dispatcher.BeginInvoke(action, DispatcherPriority.Background);
            return i;
        }
        WF.ToolStripMenuItem Mapped(ShortcutAction a, bool enabled = true) =>
            Item(ShortcutDefaults.Title(a), () => Perform(a, 250), enabled, Settings.Data.ShortcutFor(a)?.Display);

        var hasLast = Shooter.LastShot is not null && File.Exists(Shooter.LastShot);
        menu.Items.Add(Mapped(ShortcutAction.Area));
        menu.Items.Add(Mapped(ShortcutAction.Window));
        menu.Items.Add(Mapped(ShortcutAction.Screen));
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add(Item("Edit Last Shot", Shooter.EditLast, hasLast, ShortcutDefaults.Default(ShortcutAction.EditLast).Display));
        menu.Items.Add(Mapped(ShortcutAction.BringToFront, EditorWindow.HasOpenEditors));
        menu.Items.Add(Mapped(ShortcutAction.OpenAll));
        menu.Items.Add(Item("Open Image in Editor…", EditorWindow.ChooseAndOpen));
        menu.Items.Add(Item("Copy Last Shot", Shooter.CopyLast, hasLast));
        menu.Items.Add(Item("Show Last Shot in Explorer", Shooter.RevealLast, hasLast));
        menu.Items.Add(Item("Open Shots Folder", Shooter.OpenFolder));
        menu.Items.Add(Item("Change Shots Folder…", Shooter.ChooseFolder));
        menu.Items.Add(new WF.ToolStripSeparator());

        var options = new WF.ToolStripMenuItem("Options");
        options.DropDownItems.Add(Item("Keyboard Shortcuts…", ShortcutsWindow.ShowWindow));
        options.DropDownItems.Add(new WF.ToolStripSeparator());
        options.DropDownItems.Add(Item("Open Editor After Capture", () => Settings.Change(s => s.OpenEditor = !s.OpenEditor), check: Settings.Data.OpenEditor));
        options.DropDownItems.Add(Item("Copy to Clipboard", () => Settings.Change(s => s.CopyToClipboard = !s.CopyToClipboard), check: Settings.Data.CopyToClipboard));
        options.DropDownItems.Add(Item("Play Sound", () => Settings.Change(s => s.PlaySound = !s.PlaySound), check: Settings.Data.PlaySound));
        options.DropDownItems.Add(Item("Launch at Login", LaunchAtLogin.Toggle, check: LaunchAtLogin.IsEnabled));
        options.DropDownItems.Add(Item("Check for Updates Automatically", () => Settings.Change(s => s.AutoUpdate = !s.AutoUpdate), check: Settings.Data.AutoUpdate));
        menu.Items.Add(options);
        menu.Items.Add(Item("Check for Updates…", () => Updater.Check(true)));
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add(new WF.ToolStripMenuItem($"Slyy Shot {Updater.CurrentVersion}") { Enabled = false });
        menu.Items.Add(Item("Quit Slyy Shot", () => Application.Current.Shutdown()));
    }

    /// <summary>ALR-02, once: the Windows screenshot keys belong to the Snipping Tool; ours are Ctrl+Shift+5/4/3.</summary>
    private static void OfferShortcutsHint()
    {
        if (Settings.Data.ShortcutsHintShown) return;
        Settings.Change(s => s.ShortcutsHintShown = true);
        string K(ShortcutAction a) => Settings.Data.ShortcutFor(a)?.Display ?? "none";
        if (Alert.Confirm("Slyy Shot is ready",
                $"Capture an area ({K(ShortcutAction.Area)}), a window ({K(ShortcutAction.Window)}) or the screen ({K(ShortcutAction.Screen)}), "
                + "or use the Slyy Shot icon in the notification area. Win+Shift+S and PrintScreen stay with the Snipping Tool. "
                + "Pick other keys under Options > Keyboard Shortcuts….",
                "Open Keyboard Shortcuts", "Later"))
            ShortcutsWindow.ShowWindow();
    }

    /// <summary>ALR-03, once per version: leftover installers in Downloads to the Recycle Bin.</summary>
    private static void OfferInstallerCleanup()
    {
        var version = Updater.CurrentVersion.ToString();
        if (Settings.Data.CleanupAskedVersion == version) return;
        Settings.Change(s => s.CleanupAskedVersion = version);
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        string[] files;
        try { files = Directory.Exists(downloads) ? Directory.GetFiles(downloads, "SlyyShot-Setup*.exe") : Array.Empty<string>(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        if (files.Length == 0) return;
        var list = string.Join("\n", files.Select(f => "• " + f + " (to Recycle Bin)"));
        if (!Alert.Confirm("Clean up installation files?", $"Slyy Shot {version} is installed. These are no longer needed:\n\n{list}", "Clean Up", "Keep")) return;
        foreach (var f in files) Native.Recycle(f);
    }
}

/// <summary>OPT-05: HKCU Run entry; on by default for new installs (once, when running installed).</summary>
internal static class LaunchAtLogin
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Slyy Shot";

    private static string ExePath => Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "";

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(ValueName) is string v && v.Trim('"').Equals(ExePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Toggle()
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (IsEnabled) k.DeleteValue(ValueName, false); else k.SetValue(ValueName, $"\"{ExePath}\"");
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Alert.Info("Launch at Login", e.Message);
        }
    }

    /// <summary>New installs only, and only from the installed location (not a dev build or a download folder).</summary>
    public static void ApplyDefault()
    {
        if (!Settings.IsNewInstall) Settings.Data.LaunchAtLoginDefaultApplied = true; // existing install keeps its state
        if (Settings.Data.LaunchAtLoginDefaultApplied) return;
        var programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        if (!ExePath.StartsWith(programs, StringComparison.OrdinalIgnoreCase)) return;
        Settings.Change(s => s.LaunchAtLoginDefaultApplied = true);
        if (!IsEnabled) Toggle();
    }
}

/// <summary>Tray icon: viewfinder corners with a dot (as the Mac menu bar icon), white or black for the taskbar theme.</summary>
internal static class TrayIcon
{
    public static System.Drawing.Icon Create()
    {
        var light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is int v && v == 1;
        var size = WF.SystemInformation.SmallIconSize.Width;
        using var bmp = new System.Drawing.Bitmap(size, size);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var color = light ? System.Drawing.Color.Black : System.Drawing.Color.White;
            var s = size / 18f; // drawn on an 18-unit grid like the Mac icon
            using var pen = new System.Drawing.Pen(color, 1.6f * s) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            float a = 1.5f * s, b = size - 1.5f * s, arm = 4.5f * s;
            foreach (var (x, y, dx, dy) in new[] { (a, a, arm, arm), (b, a, -arm, arm), (a, b, arm, -arm), (b, b, -arm, -arm) })
                g.DrawLines(pen, new[] { new System.Drawing.PointF(x, y + dy), new System.Drawing.PointF(x, y), new System.Drawing.PointF(x + dx, y) });
            using var brush = new System.Drawing.SolidBrush(color);
            g.FillEllipse(brush, 5 * s, 5 * s, size - 10 * s, size - 10 * s);
        }
        var h = bmp.GetHicon();
        var icon = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        return icon;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
}
