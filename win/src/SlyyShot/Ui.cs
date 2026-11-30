using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SlyyShot.Core;

namespace SlyyShot;

/// <summary>Colour helpers between Core and WPF.</summary>
internal static class Colours
{
    public static Color Of(Rgb c) => Color.FromRgb(c.R, c.G, c.B);
    public static Rgb Of(Color c) => new(c.R, c.G, c.B);
    public static SolidColorBrush Brush(Color c, double alpha = 1)
    {
        var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B));
        b.Freeze();
        return b;
    }
    public static readonly Color Accent = Color.FromRgb(0x00, 0x5F, 0xB8); // Windows default accent, readable with white
}

/// <summary>Sounds (README "Conventions"): capture, copy, trash. Own WAVs (Assets/), synthesized by win/scripts/make_sounds.py.</summary>
internal static class Sounds
{
    /// <summary>CAP-11: capture sound, muted by Play Sound.</summary>
    public static void Capture() { if (Settings.Data.PlaySound) Play("capture.wav"); }
    /// <summary>CLIP-02: copy sound, muted by Play Sound.</summary>
    public static void Copy() { if (Settings.Data.PlaySound) Play("copy.wav"); }
    /// <summary>ED-30: trash sound, always (confirms a destructive action).</summary>
    public static void Trash() => Play("trash.wav");
    public static void Beep() => Native.MessageBeep(0xFFFFFFFF);

    private static void Play(string name)
    {
        try
        {
            var stream = typeof(Sounds).Assembly.GetManifestResourceStream(name);
            if (stream is null) return;
            var player = new SoundPlayer(stream);
            player.Play(); // async; the player keeps the stream
        }
        catch (Exception e) when (e is InvalidOperationException or IOException) { Log.Error("sound " + name, e); }
    }
}

/// <summary>Clipboard (spec CLIP-01): one entry with PNG, a DIB bitmap and (for files) the file drop list.</summary>
internal static class ClipboardWriter
{
    public static void CopyFile(string path)
    {
        try
        {
            var bmp = Images.Load(path);
            Copy(bmp, File.ReadAllBytes(path), path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException) { Log.Error("copy file", e); }
    }

    public static void Copy(BitmapSource image, byte[] png, string? file)
    {
        var data = new DataObject();
        data.SetImage(image);
        data.SetData("PNG", new MemoryStream(png), false);
        if (file is not null) data.SetFileDropList(new StringCollection { file });
        // The clipboard can be held open by another app for a moment: retry briefly.
        for (var i = 0; i < 5; i++)
        {
            try { Clipboard.SetDataObject(data, true); return; }
            catch (COMException) { Thread.Sleep(60); }
        }
        Log.Info("clipboard busy, copy skipped");
    }
}

/// <summary>Image loading / PNG writing shared by capture and editor.</summary>
internal static class Images
{
    /// <summary>Decoded fully into memory (file not locked), frozen.</summary>
    public static BitmapSource Load(string path)
    {
        using var fs = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        frame.Freeze();
        return frame;
    }

    public static byte[] Png(BitmapSource bmp)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>Atomic write (temp file + replace), so a failed save never leaves half a PNG.</summary>
    public static void WriteAtomic(string path, byte[] data)
    {
        var tmp = path + ".slyy-tmp";
        File.WriteAllBytes(tmp, data);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Pixels as BGRA32 (stride = 4 × width).</summary>
    public static byte[] Bgra(BitmapSource bmp)
    {
        var src = bmp.Format == PixelFormats.Bgra32 ? bmp : new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
        var px = new byte[src.PixelWidth * src.PixelHeight * 4];
        src.CopyPixels(px, src.PixelWidth * 4, 0);
        return px;
    }

    public static BitmapSource FromBgra(byte[] px, int w, int h, double dpiX, double dpiY)
    {
        var b = BitmapSource.Create(w, h, dpiX, dpiY, PixelFormats.Bgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }
}

/// <summary>Shell helpers.</summary>
internal static class Shell
{
    public static void ShowInExplorer(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });

    public static void OpenFolder(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = false });
}

/// <summary>Window placement in physical pixels (per-monitor DPI v2).</summary>
internal static class Placement
{
    public static IntPtr Hwnd(Window w) => new WindowInteropHelper(w).EnsureHandle();

    /// <summary>Tool window that never takes focus (thumbnail, capture hint).</summary>
    public static void MakeNoActivate(Window w)
    {
        var h = Hwnd(w);
        var ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, new IntPtr(ex | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW));
    }

    /// <summary>Bring an app window to the front even if another app is active (ALR-01, ED-06).</summary>
    public static void Front(Window w)
    {
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Show();
        w.Topmost = true;  // lifts above other apps' windows ...
        w.Topmost = false; // ... without staying "always on top"
        w.Activate();
        Native.SetForegroundWindow(Hwnd(w));
    }

    /// <summary>The monitor with the mouse cursor: (bounds, work area) in physical pixels, and its DPI.</summary>
    public static (Native.RECT Bounds, Native.RECT Work, double Dpi) CursorMonitor()
    {
        Native.GetCursorPos(out var p);
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y));
        var mon = Native.MonitorFromPoint(p, Native.MONITOR_DEFAULTTONEAREST);
        static Native.RECT R(System.Drawing.Rectangle r) => new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
        return (R(screen.Bounds), R(screen.WorkingArea), Native.MonitorDpi(mon));
    }
}

/// <summary>
/// Modal message window that stays in front of other apps until answered (spec ALR-01):
/// title, text, optional extra control, buttons (first = default, last = cancel when cancel is set).
/// </summary>
internal sealed class Alert : Window
{
    private int chosen = -1;

    private Alert(string title, string text, string[] buttons, FrameworkElement? extra, bool lastIsCancel)
    {
        Title = "Slyy Shot";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true; // findable with Alt+Tab while it waits
        Topmost = true;
        MaxWidth = 520;
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        if (text.Length > 0) panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        if (extra is not null) { extra.Margin = new Thickness(0, 0, 0, 12); panel.Children.Add(extra); }
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        for (var i = 0; i < buttons.Length; i++)
        {
            var index = i;
            var b = new Button { Content = buttons[i], MinWidth = 80, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(8, 0, 0, 0) };
            if (i == 0) b.IsDefault = true;
            if (lastIsCancel && i == buttons.Length - 1) b.IsCancel = true;
            b.Click += (_, _) => { chosen = index; DialogResult = true; };
            row.Children.Add(b);
        }
        panel.Children.Add(row);
        Content = panel;
        Loaded += (_, _) =>
        {
            Activate(); // stays Topmost until answered
            Native.SetForegroundWindow(Placement.Hwnd(this));
            if (extra is TextBox tb) { tb.Focus(); tb.SelectAll(); }
        };
    }

    /// <summary>Index of the chosen button; -1 = closed (Esc / window close).</summary>
    public static int Show(string title, string text, string[] buttons, FrameworkElement? extra = null, bool lastIsCancel = true, Window? owner = null)
    {
        var a = new Alert(title, text, buttons, extra, lastIsCancel && buttons.Length > 1);
        if (owner is { IsVisible: true }) { a.Owner = owner; a.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        a.ShowDialog();
        return a.chosen;
    }

    public static void Info(string title, string text) => Show(title, text, new[] { "OK" }, lastIsCancel: false);

    public static bool Confirm(string title, string text, string action, string cancel) =>
        Show(title, text, new[] { action, cancel }) == 0;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { chosen = -1; Close(); }
        base.OnKeyDown(e);
    }
}
