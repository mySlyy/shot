using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SlyyShot.Editor;

namespace SlyyShot;

/// <summary>
/// Floating thumbnail after a capture (spec 004): bottom right of the work area of the monitor with the mouse,
/// never takes focus. Edit / Copy / Show / ✕; click on the image = Edit. Closes after 8 s unless hovered.
/// </summary>
internal sealed class ShotPreview : Window
{
    private static ShotPreview? current;
    private readonly string path;
    private readonly DispatcherTimer timer = new();
    private readonly (Native.RECT Bounds, Native.RECT Work, double Dpi) monitor;

    public static void Show(string path)
    {
        current?.CloseNow();
        try
        {
            var p = new ShotPreview(path);
            current = p;
            p.Show();
        }
        catch (Exception e) when (e is System.IO.IOException or NotSupportedException) { Log.Error("preview", e); }
    }

    private ShotPreview(string path)
    {
        this.path = path;
        monitor = Placement.CursorMonitor();
        var image = Images.Load(path);
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false; // PRE-01
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000;
        Top = -32000;
        Opacity = 0;

        // PRE-02: thumbnail max 240 × 150, min 140 × 60, panel min 260 wide.
        var scale = Math.Min(Math.Min(240 / Math.Max(image.Width, 1), 150 / Math.Max(image.Height, 1)), 1);
        var thumb = new Image { Source = image, Stretch = Stretch.Uniform, Width = Math.Max(140, image.Width * scale), Height = Math.Max(60, image.Height * scale), Cursor = Cursors.Hand, ToolTip = "Edit" };
        thumb.MouseLeftButtonUp += (_, _) => Edit();

        Button B(string text, string tip, Action a, bool accent = false)
        {
            var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0), Focusable = false };
            if (accent) { b.Background = Colours.Brush(Colours.Accent); b.Foreground = Brushes.White; }
            b.Click += (_, _) => a();
            return b;
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(B("Edit", "Edit", Edit, accent: true));
        row.Children.Add(B("Copy", "Copy", CopyImage));
        row.Children.Add(B("Show", "Show in Explorer", Reveal));
        row.Children.Add(B("✕", "Close", CloseNow));

        var stack = new StackPanel { MinWidth = 244 };
        stack.Children.Add(thumb);
        stack.Children.Add(row);
        Content = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x2B, 0x2B, 0x2B)),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(8),
            Margin = new Thickness(10), // room for the shadow
            Child = stack,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.5 },
        };
        SourceInitialized += (_, _) => Placement.MakeNoActivate(this);
        Loaded += (_, _) =>
        {
            PlaceBottomRight();
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.15))); // PRE-04
        };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(PlaceBottomRight, DispatcherPriority.Loaded);
        timer.Tick += (_, _) => DismissIfIdle();
        Schedule(8);
    }

    /// <summary>16 px from the bottom-right corner of the work area, in physical pixels.</summary>
    private void PlaceBottomRight()
    {
        var hwnd = Placement.Hwnd(this);
        Native.GetWindowRect(hwnd, out var r);
        var margin = (int)Math.Round((16 - 10) * monitor.Dpi / 96); // the border's 10 DIP shadow margin counts
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, monitor.Work.Right - r.Width - margin, monitor.Work.Bottom - r.Height - margin, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
    }

    private void Schedule(double seconds)
    {
        timer.Stop();
        timer.Interval = TimeSpan.FromSeconds(seconds);
        timer.Start();
    }

    private void DismissIfIdle()
    {
        if (IsMouseOver) Schedule(2); else CloseNow();
    }

    private void CloseNow()
    {
        timer.Stop();
        if (current == this) current = null;
        Close();
    }

    private void Edit() { CloseNow(); EditorWindow.Open(path); }
    private void Reveal() { CloseNow(); Shell.ShowInExplorer(path); }

    private void CopyImage() // PRE-05
    {
        ClipboardWriter.CopyFile(path);
        Sounds.Copy();
        Schedule(3);
    }
}
