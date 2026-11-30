using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
    private readonly Button copyButton;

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

        // PRE-02: thumbnail max 248 × 150, min 140 × 60. PRE-07: one ink panel on Mac and Win, 272 wide:
        // header (mark, file name in mono, close), image, Edit (blue) / Copy / Show (links) + pixel size in mono.
        var scale = Math.Min(Math.Min(248 / Math.Max(image.Width, 1), 150 / Math.Max(image.Height, 1)), 1);
        var thumb = new Image { Source = image, Stretch = Stretch.Uniform, Width = Math.Max(140, image.Width * scale), Height = Math.Max(60, image.Height * scale), Cursor = Cursors.Hand, ToolTip = "Edit", Margin = new Thickness(0, 10, 0, 10) };
        thumb.MouseLeftButtonUp += (_, _) => Edit();

        var close = Brand.Plain(new TextBlock { Text = "✕", FontSize = 11, Foreground = Brand.B(Brand.OnInkMuted) }, "Close", CloseNow);
        close.Width = close.Height = 24;
        DockPanel.SetDock(close, Dock.Right);
        var dot = Brand.Dot(8);
        dot.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(dot, Dock.Left);
        var header = new DockPanel { Children = { close, dot, Brand.MonoText(System.IO.Path.GetFileName(path), 11, Brand.OnInk) } };

        copyButton = Brand.Link("Copy", "Copy", CopyImage, Colors.White);
        var edit = Brand.Primary("Edit", "Edit", Edit);
        edit.Focusable = false;
        copyButton.Focusable = false;
        var show = Brand.Link("Show", "Show in Explorer", Reveal, Colors.White);
        show.Focusable = false;
        copyButton.Margin = show.Margin = new Thickness(14, 0, 0, 0);
        var pixels = Brand.MonoText($"{image.PixelWidth} × {image.PixelHeight}", 10, Brand.OnInkMuted);
        DockPanel.SetDock(pixels, Dock.Right);
        var row = new DockPanel { LastChildFill = false, Children = { pixels, edit, copyButton, show } };
        foreach (UIElement c in new UIElement[] { edit, copyButton, show }) DockPanel.SetDock(c, Dock.Left);

        var stack = new StackPanel { Width = 248 };
        TextElement.SetFontFamily(stack, Brand.Ui);
        stack.Children.Add(header);
        stack.Children.Add(thumb);
        stack.Children.Add(row);
        Content = new Border
        {
            Background = Brand.B(Brand.Ink),
            CornerRadius = new CornerRadius(8), // Windows 11 radius
            Padding = new Thickness(12),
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
        copyButton.Content = "✓ Copied"; // PRE-05: visible state for its 3 s, not only the sound
        Schedule(3);
    }
}
