using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SlyyShot.Capture;

/// <summary>A captured bitmap in physical pixels plus the DPI it was shown at (WPF then sizes it like the screen did).</summary>
internal sealed record Grab(BitmapSource Image);

/// <summary>A top-level window candidate for window capture (CAP-02), bounds without the drop shadow.</summary>
internal sealed record WindowInfo(IntPtr Hwnd, Native.RECT Bounds);

/// <summary>Screen pixels via GDI BitBlt (CAPTUREBLT: layered windows included) and window pixels via PrintWindow.</summary>
internal static class ScreenGrabber
{
    /// <summary>Pixels of `r` (physical, virtual-screen coordinates) as an opaque BGR32 bitmap at `dpi`.</summary>
    public static BitmapSource Screen(Native.RECT r, double dpi)
    {
        var screenDc = Native.GetDC(IntPtr.Zero);
        try { return Blt(screenDc, r.Width, r.Height, dpi, (dst, w, h) => Native.BitBlt(dst, 0, 0, w, h, screenDc, r.Left, r.Top, Native.SRCCOPY | Native.CAPTUREBLT)); }
        finally { Native.ReleaseDC(IntPtr.Zero, screenDc); }
    }

    /// <summary>
    /// A window's own pixels (even where other windows cover it) via PrintWindow(PW_RENDERFULLCONTENT), cut to the
    /// DWM frame bounds (no invisible resize border / shadow). Null when the window refuses (then use the screen pixels).
    /// </summary>
    public static BitmapSource? Window(IntPtr hwnd, Native.RECT frame, double dpi)
    {
        if (!Native.GetWindowRect(hwnd, out var full) || full.Width <= 0 || full.Height <= 0) return null;
        var screenDc = Native.GetDC(IntPtr.Zero);
        try
        {
            var ok = true;
            var whole = Blt(screenDc, full.Width, full.Height, dpi, (dst, _, _) => ok = Native.PrintWindow(hwnd, dst, Native.PW_RENDERFULLCONTENT));
            if (!ok || IsBlank(whole)) return null;
            var x = Math.Max(0, frame.Left - full.Left);
            var y = Math.Max(0, frame.Top - full.Top);
            var w = Math.Min(frame.Width, whole.PixelWidth - x);
            var h = Math.Min(frame.Height, whole.PixelHeight - y);
            if (w <= 0 || h <= 0) return null;
            var cropped = new CroppedBitmap(whole, new System.Windows.Int32Rect(x, y, w, h));
            var px = new byte[w * h * 4];
            cropped.CopyPixels(px, w * 4, 0);
            var result = BitmapSource.Create(w, h, dpi, dpi, PixelFormats.Bgr32, null, px, w * 4);
            result.Freeze();
            return result;
        }
        finally { Native.ReleaseDC(IntPtr.Zero, screenDc); }
    }

    /// <summary>Draws into a 32-bit top-down DIB section with `paint`, returns its pixels as a frozen bitmap.</summary>
    private static BitmapSource Blt(IntPtr refDc, int w, int h, double dpi, Func<IntPtr, int, int, bool> paint)
    {
        var mem = Native.CreateCompatibleDC(refDc);
        var bmi = new Native.BITMAPINFOHEADER { biSize = Marshal.SizeOf<Native.BITMAPINFOHEADER>(), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var dib = Native.CreateDIBSection(mem, ref bmi, 0, out var bits, IntPtr.Zero, 0);
        var old = Native.SelectObject(mem, dib);
        try
        {
            paint(mem, w, h);
            var px = new byte[w * h * 4];
            Marshal.Copy(bits, px, 0, px.Length);
            var b = BitmapSource.Create(w, h, dpi, dpi, PixelFormats.Bgr32, null, px, w * 4);
            b.Freeze();
            return b;
        }
        finally
        {
            Native.SelectObject(mem, old);
            Native.DeleteObject(dib);
            Native.DeleteDC(mem);
        }
    }

    /// <summary>All black: PrintWindow failed silently (e.g. some GPU-rendered windows).</summary>
    private static bool IsBlank(BitmapSource b)
    {
        var px = new byte[b.PixelWidth * b.PixelHeight * 4];
        b.CopyPixels(px, b.PixelWidth * 4, 0);
        for (var i = 0; i < px.Length; i += 4 * 97) // sampled
            if (px[i] != 0 || px[i + 1] != 0 || px[i + 2] != 0) return false;
        return true;
    }

    /// <summary>Visible top-level windows, front to back, with their DWM frame bounds (CAP-02). Enumerated before the overlays exist.</summary>
    public static List<WindowInfo> Windows()
    {
        var list = new List<WindowInfo>();
        var cls = new StringBuilder(64);
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            cls.Clear();
            Native.GetClassName(h, cls, cls.Capacity);
            var c = cls.ToString();
            if (c is "Progman" or "WorkerW") return true; // desktop
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, Marshal.SizeOf<Native.RECT>()) != 0
                && !Native.GetWindowRect(h, out r)) return true;
            if (r.Width < 8 || r.Height < 8) return true;
            list.Add(new WindowInfo(h, r));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// <summary>Front-most window containing the physical point.</summary>
    public static WindowInfo? WindowAt(IReadOnlyList<WindowInfo> windows, int x, int y)
    {
        foreach (var w in windows) if (w.Bounds.Contains(x, y)) return w;
        return null;
    }
}
