using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace SlyyShot.Capture;

/// <summary>
/// Interactive capture (spec CAP-01, CAP-02): the screens are frozen, one overlay per monitor shows the frozen
/// pixels. Area: drag a rectangle (within one monitor). Window: hover highlights, click captures.
/// Space toggles area/window, Esc cancels. Result: the captured bitmap, or null when cancelled.
/// </summary>
internal sealed class CaptureSession
{
    public enum Kind { Area, Window }

    internal sealed record Monitor(Native.RECT Bounds, double Dpi, BitmapSource Frozen);

    private readonly List<Monitor> monitors = new();
    private readonly List<OverlayWindow> overlays = new();
    private readonly List<WindowInfo> windows;
    private readonly TaskCompletionSource<BitmapSource?> done = new();
    private WindowInfo? hovered;

    public Kind Mode { get; private set; }

    private CaptureSession(Kind kind)
    {
        Mode = kind;
        windows = ScreenGrabber.Windows(); // before our overlays exist
        foreach (var s in System.Windows.Forms.Screen.AllScreens)
        {
            var b = new Native.RECT { Left = s.Bounds.Left, Top = s.Bounds.Top, Right = s.Bounds.Right, Bottom = s.Bounds.Bottom };
            var center = new Native.POINT { X = b.Left + b.Width / 2, Y = b.Top + b.Height / 2 };
            var dpi = Native.MonitorDpi(Native.MonitorFromPoint(center, Native.MONITOR_DEFAULTTONEAREST));
            monitors.Add(new Monitor(b, dpi, ScreenGrabber.Screen(b, dpi)));
        }
    }

    public static Task<BitmapSource?> Run(Kind kind)
    {
        var session = new CaptureSession(kind);
        session.Show();
        return session.done.Task;
    }

    private void Show()
    {
        foreach (var m in monitors) overlays.Add(new OverlayWindow(this, m));
        foreach (var o in overlays) o.Show();
        Native.GetCursorPos(out var p);
        var home = overlays.FirstOrDefault(o => o.Monitor.Bounds.Contains(p.X, p.Y)) ?? overlays[0];
        home.Activate();
        Native.SetForegroundWindow(Placement.Hwnd(home));
        UpdateHover();
    }

    public void ToggleMode()
    {
        Mode = Mode == Kind.Area ? Kind.Window : Kind.Area;
        foreach (var o in overlays) o.ModeChanged();
        UpdateHover();
    }

    /// <summary>Window mode: the front-most window under the cursor, highlighted on every monitor it touches.</summary>
    public void UpdateHover()
    {
        Native.GetCursorPos(out var p);
        hovered = Mode == Kind.Window ? ScreenGrabber.WindowAt(windows, p.X, p.Y) : null;
        foreach (var o in overlays) o.ShowHover(hovered?.Bounds);
    }

    public void Cancel() => Finish(null);

    /// <summary>Area done: the frozen pixels of `r` (physical, within one monitor).</summary>
    public void AreaChosen(Monitor m, Int32Rect r)
    {
        var crop = new CroppedBitmap(m.Frozen, r);
        var px = new byte[r.Width * r.Height * 4];
        crop.CopyPixels(px, r.Width * 4, 0);
        var b = BitmapSource.Create(r.Width, r.Height, m.Dpi, m.Dpi, PixelFormats.Bgr32, null, px, r.Width * 4);
        b.Freeze();
        Finish(b);
    }

    /// <summary>Window done: its own pixels (PrintWindow); fallback: the frozen screen pixels of its bounds.</summary>
    public void WindowClicked()
    {
        UpdateHover();
        var w = hovered;
        if (w is null) return;
        CloseOverlays();
        var center = new Native.POINT { X = w.Bounds.Left + w.Bounds.Width / 2, Y = w.Bounds.Top + w.Bounds.Height / 2 };
        var dpi = Native.MonitorDpi(Native.MonitorFromPoint(center, Native.MONITOR_DEFAULTTONEAREST));
        var own = ScreenGrabber.Window(w.Hwnd, w.Bounds, dpi);
        if (own is not null) { done.TrySetResult(own); return; }
        var m = monitors.FirstOrDefault(x => x.Bounds.Contains(center.X, center.Y)) ?? monitors[0];
        var left = Math.Max(w.Bounds.Left, m.Bounds.Left) - m.Bounds.Left;
        var top = Math.Max(w.Bounds.Top, m.Bounds.Top) - m.Bounds.Top;
        var right = Math.Min(w.Bounds.Right, m.Bounds.Right) - m.Bounds.Left;
        var bottom = Math.Min(w.Bounds.Bottom, m.Bounds.Bottom) - m.Bounds.Top;
        if (right - left < 1 || bottom - top < 1) { done.TrySetResult(null); return; }
        AreaChosen(m, new Int32Rect(left, top, right - left, bottom - top));
    }

    private void Finish(BitmapSource? result)
    {
        CloseOverlays();
        done.TrySetResult(result);
    }

    private void CloseOverlays()
    {
        foreach (var o in overlays) o.Close();
        overlays.Clear();
    }
}

/// <summary>Full-screen frozen copy of one monitor with the selection / highlight drawn on top.</summary>
internal sealed class OverlayWindow : Window
{
    private readonly CaptureSession session;
    public CaptureSession.Monitor Monitor { get; }
    private readonly Canvas canvas = new();
    private readonly Rectangle selection = new() { Stroke = Brushes.White, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)), Visibility = Visibility.Collapsed };
    private readonly Rectangle selectionShadow = new() { Stroke = Brushes.Black, StrokeThickness = 1, Visibility = Visibility.Collapsed };
    private readonly Border sizeLabel = new() { Background = new SolidColorBrush(Color.FromArgb(0xCC, 0, 0, 0)), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), Visibility = Visibility.Collapsed };
    private readonly TextBlock sizeText = new() { Foreground = Brushes.White, FontSize = 12 };
    private readonly Rectangle hover = new() { Fill = new SolidColorBrush(Color.FromArgb(0x55, 0x3A, 0x8D, 0xFF)), Stroke = new SolidColorBrush(Color.FromRgb(0x3A, 0x8D, 0xFF)), StrokeThickness = 2, Visibility = Visibility.Collapsed };
    private readonly Border hint = new() { Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x20, 0x20, 0x20)), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 5, 10, 5), IsHitTestVisible = false };
    private readonly TextBlock hintText = new() { Foreground = Brushes.White, FontSize = 13 };
    private Point? start;

    public OverlayWindow(CaptureSession session, CaptureSession.Monitor monitor)
    {
        this.session = session;
        Monitor = monitor;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; // positioned in pixels once the handle exists
        Top = -32000;
        Width = 100;
        Height = 100;
        Background = new ImageBrush(monitor.Frozen) { Stretch = Stretch.Fill };
        sizeLabel.Child = sizeText;
        hint.Child = hintText;
        canvas.Children.Add(hover);
        canvas.Children.Add(selectionShadow);
        canvas.Children.Add(selection);
        canvas.Children.Add(sizeLabel);
        canvas.Children.Add(hint);
        canvas.Background = Brushes.Transparent; // hit-testable everywhere
        Content = canvas;
        SourceInitialized += (_, _) => Place();
        DpiChanged += (_, _) => Place();
        Loaded += (_, _) => { Place(); ModeChanged(); };
    }

    /// <summary>Exactly the monitor, in physical pixels.</summary>
    private void Place() =>
        Native.SetWindowPos(Placement.Hwnd(this), Native.HWND_TOPMOST, Monitor.Bounds.Left, Monitor.Bounds.Top,
            Monitor.Bounds.Width, Monitor.Bounds.Height, Native.SWP_SHOWWINDOW);

    private double PxPerDipX => ActualWidth > 0 ? Monitor.Bounds.Width / ActualWidth : 1;
    private double PxPerDipY => ActualHeight > 0 ? Monitor.Bounds.Height / ActualHeight : 1;

    public void ModeChanged()
    {
        Cursor = session.Mode == CaptureSession.Kind.Area ? Cursors.Cross : Cursors.Hand;
        hintText.Text = session.Mode == CaptureSession.Kind.Area
            ? "Drag to capture an area   ·   Space: window   ·   Esc: cancel"
            : "Click a window   ·   Space: area   ·   Esc: cancel";
        start = null;
        selection.Visibility = selectionShadow.Visibility = sizeLabel.Visibility = Visibility.Collapsed;
        hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(hint, Math.Max(0, (ActualWidth - hint.DesiredSize.Width) / 2));
        Canvas.SetTop(hint, 24);
    }

    /// <summary>Highlight of the hovered window's part on this monitor (physical bounds -> local DIPs).</summary>
    public void ShowHover(Native.RECT? b)
    {
        if (b is not { } r || r.Right <= Monitor.Bounds.Left || r.Left >= Monitor.Bounds.Right || r.Bottom <= Monitor.Bounds.Top || r.Top >= Monitor.Bounds.Bottom)
        {
            hover.Visibility = Visibility.Collapsed;
            return;
        }
        var l = (Math.Max(r.Left, Monitor.Bounds.Left) - Monitor.Bounds.Left) / PxPerDipX;
        var t = (Math.Max(r.Top, Monitor.Bounds.Top) - Monitor.Bounds.Top) / PxPerDipY;
        var rr = (Math.Min(r.Right, Monitor.Bounds.Right) - Monitor.Bounds.Left) / PxPerDipX;
        var bb = (Math.Min(r.Bottom, Monitor.Bounds.Bottom) - Monitor.Bounds.Top) / PxPerDipY;
        Canvas.SetLeft(hover, l);
        Canvas.SetTop(hover, t);
        hover.Width = Math.Max(0, rr - l);
        hover.Height = Math.Max(0, bb - t);
        hover.Visibility = Visibility.Visible;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (session.Mode == CaptureSession.Kind.Window) { session.WindowClicked(); return; }
        start = e.GetPosition(canvas);
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (session.Mode == CaptureSession.Kind.Window) { session.UpdateHover(); return; }
        if (start is not { } s) return;
        var p = Clamp(e.GetPosition(canvas));
        var r = new Rect(s, p);
        foreach (var shape in new[] { selection, selectionShadow })
        {
            Canvas.SetLeft(shape, r.X);
            Canvas.SetTop(shape, r.Y);
            shape.Width = r.Width;
            shape.Height = r.Height;
            shape.Visibility = Visibility.Visible;
        }
        var px = PixelRect(r);
        sizeText.Text = $"{px.Width} × {px.Height}";
        Canvas.SetLeft(sizeLabel, r.Right + 6);
        Canvas.SetTop(sizeLabel, r.Bottom + 6);
        sizeLabel.Visibility = Visibility.Visible;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (session.Mode != CaptureSession.Kind.Area || start is not { } s) return;
        ReleaseMouseCapture();
        start = null;
        var px = PixelRect(new Rect(s, Clamp(e.GetPosition(canvas))));
        if (px.Width < 3 || px.Height < 3)
        {
            selection.Visibility = selectionShadow.Visibility = sizeLabel.Visibility = Visibility.Collapsed;
            return; // a click, not a drag: keep waiting
        }
        session.AreaChosen(Monitor, px);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape) { session.Cancel(); e.Handled = true; }
        else if (e.Key == Key.Space) { session.ToggleMode(); e.Handled = true; }
    }

    private Point Clamp(Point p) => new(Math.Clamp(p.X, 0, ActualWidth), Math.Clamp(p.Y, 0, ActualHeight));

    /// <summary>Local DIP rectangle -> pixel rectangle inside the frozen monitor image.</summary>
    private Int32Rect PixelRect(Rect r)
    {
        var x = (int)Math.Round(r.X * PxPerDipX);
        var y = (int)Math.Round(r.Y * PxPerDipY);
        var w = Math.Min((int)Math.Round(r.Right * PxPerDipX), Monitor.Frozen.PixelWidth) - x;
        var h = Math.Min((int)Math.Round(r.Bottom * PxPerDipY), Monitor.Frozen.PixelHeight) - y;
        return new Int32Rect(x, y, Math.Max(0, w), Math.Max(0, h));
    }
}
