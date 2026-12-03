using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using IOPath = System.IO.Path;
using SlyyShot.Core;

namespace SlyyShot.Editor;

/// <summary>Annotation editor, one window per image (spec 005).</summary>
internal sealed class EditorWindow : Window
{
    // ---------------------------------------------------------------- all editors

    private static readonly List<EditorWindow> Editors = new();
    /// <summary>File renamed in an editor (old, new) / moved to the Recycle Bin.</summary>
    public static event Action<string, string>? Renamed;
    public static event Action<string>? Deleted;

    /// <summary>APP-03 / Open dialog / Open All: image types the editor opens.</summary>
    public static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".heic", ".gif", ".bmp" };
    private const string OpenFilter = "Images|*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.heic;*.gif;*.bmp";
    /// <summary>ED-07: above this many shots, Open All asks first.</summary>
    private const int OpenAllLimit = 20;

    public static bool HasOpenEditors => Editors.Count > 0;

    /// <summary>ED-01: open, or bring the existing window of this file to the front.</summary>
    public static void Open(string path)
    {
        var full = IOPath.GetFullPath(path);
        var existing = Editors.FirstOrDefault(e => string.Equals(e.path, full, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) { Placement.Front(existing); return; }
        System.Windows.Media.Imaging.BitmapSource image;
        try { image = Images.Load(full); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException)
        {
            Alert.Info("Cannot open image", full);
            return;
        }
        var w = new EditorWindow(full, image);
        Editors.Add(w);
        w.ShowPlaced();
    }

    /// <summary>ED-06: every editor in front (minimised ones restored), the newest focused. None: beep.</summary>
    public static void BringAllToFront()
    {
        if (Editors.Count == 0) { Sounds.Beep(); return; }
        foreach (var e in Editors) Placement.Front(e);
        Placement.Front(Editors[^1]);
    }

    /// <summary>ED-07: all images of the shots folder, oldest first (the newest ends on top).</summary>
    public static void OpenAllInFolder()
    {
        var folder = Settings.Folder;
        List<FileInfo> shots;
        try
        {
            shots = new DirectoryInfo(folder).EnumerateFiles()
                .Where(f => (f.Attributes & FileAttributes.Hidden) == 0 && Extensions.Contains(f.Extension.ToLowerInvariant()))
                .OrderBy(f => f.LastWriteTimeUtc).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { shots = new List<FileInfo>(); }
        if (shots.Count == 0) { Alert.Info("No shots to open", $"{folder} has no images."); return; }
        var open = shots;
        if (shots.Count > OpenAllLimit)
        {
            var choice = Alert.Show($"Open all {shots.Count} shots?", "Each shot opens in its own editor window.",
                new[] { $"Open Newest {OpenAllLimit}", $"Open All {shots.Count}", "Cancel" });
            if (choice == 0) open = shots.Skip(shots.Count - OpenAllLimit).ToList();
            else if (choice != 1) return;
        }
        foreach (var f in open) Open(f.FullName);
    }

    /// <summary>MENU-07: Open dialog in the shots folder.</summary>
    public static void ChooseAndOpen()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = OpenFilter, InitialDirectory = Directory.Exists(Settings.Folder) ? Settings.Folder : null };
        if (d.ShowDialog() == true) Open(d.FileName);
    }

    // ---------------------------------------------------------------- one editor

    private string path;
    private readonly EditorSurface surface;
    private readonly ScrollViewer scroll = new();
    private readonly ScaleTransform zoom = new(1, 1);
    private readonly Dictionary<Tool, ToggleButton> toolButtons = new();
    private readonly Button colorButton = new();
    private readonly Rectangle colorFace = new() { Width = 16, Height = 16, RadiusX = 3, RadiusY = 3 };
    private readonly ToggleButton[] widths = new ToggleButton[3];
    /// <summary>ED-35: size, zoom, type, folder in mono on an ink line under the shot; crop hint while Crop is active.</summary>
    private readonly TextBlock status = Brand.MonoText("", 11, Brand.OnInk);
    private int savedChangeCount;
    private bool closingWithoutPrompt;

    private bool IsDirty => surface.ChangeCount != savedChangeCount;
    private bool CanSaveInPlace => IOPath.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase);

    private EditorWindow(string path, System.Windows.Media.Imaging.BitmapSource image)
    {
        this.path = path;
        surface = new EditorSurface(image);
        surface.Changed += UpdateTitle;
        surface.ToolChanged += SyncTool;
        surface.MarkSelected += m => { ShowColor(m.Color); SelectWidth(NearestWidth(m.Width)); };
        // Soft shadow around the visible shot; follows an applied crop (outside is transparent).
        surface.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.45 };
        BuildUI();
        UpdateTitle();
        MinWidth = 640;
        MinHeight = 360;
        PreviewKeyDown += OnKeys;
        Closing += OnClosing;
        Closed += (_, _) => Editors.Remove(this);
        try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(typeof(EditorWindow).Assembly.GetManifestResourceStream("slyyshot.ico")!); }
        catch (Exception e) when (e is ArgumentNullException or NotSupportedException or FileFormatException) { }
    }

    private void BuildUI()
    {
        var bar = new DockPanel { LastChildFill = false, Margin = new Thickness(10, 6, 12, 6) };
        TextElement.SetFontFamily(bar, Brand.Ui);

        // ED-34: 13 square tool buttons, key letter in mono, active tool blue.
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var t in Tools.All)
        {
            var (title, key) = Tools.Info(t);
            var b = Brand.Tool(Icons.For(t), key.ToString(), title);
            b.Margin = new Thickness(0, 0, 2, 0);
            var tool = t;
            b.Click += (_, _) => { surface.FinishText(); surface.Tool = tool; surface.Focus(); };
            toolButtons[t] = b;
            tools.Children.Add(b);
        }
        bar.Children.Add(tools);
        bar.Children.Add(new Border { Width = 1, Height = 28, Background = Brand.B(Brand.Rule), Margin = new Thickness(8, 0, 8, 0) });

        // ED-22: colour pull-down of the 12 palette swatches, no colour panel; square, 1 px rule frame.
        colorButton.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { colorFace, new TextBlock { Text = " ▾", VerticalAlignment = VerticalAlignment.Center } } };
        colorButton.ToolTip = "Color";
        colorButton.Padding = new Thickness(8, 4, 8, 4);
        colorButton.Height = 32;
        colorButton.Background = Brushes.White;
        colorButton.BorderBrush = Brand.B(Brand.Rule);
        colorButton.BorderThickness = new Thickness(1);
        colorButton.Style = Brand.PlainStyle;
        colorButton.Focusable = false;
        colorButton.Click += (_, _) => ShowColorMenu();
        bar.Children.Add(colorButton);
        ShowColor(surface.Color);

        // ED-23: Thin / Medium / Thick as three square toggles; selected = ink with a white bar.
        var widthRow = new StackPanel { Orientation = Orientation.Horizontal };
        string[] widthNames = { "Thin", "Medium", "Thick" };
        double[] bars = { 2, 4, 7 };
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            widths[i] = Brand.WidthToggle(bars[i], widthNames[i] + " line / text and number size");
            widths[i].Click += (_, _) => ApplyWidth(index);
            widthRow.Children.Add(widths[i]);
        }
        SelectWidth(1);
        bar.Children.Add(new Border { Child = widthRow, BorderBrush = Brand.B(Brand.Rule), BorderThickness = new Thickness(1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });

        T Right<T>(T e, double left) where T : FrameworkElement
        {
            e.Margin = new Thickness(left, 0, 0, 0);
            e.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(e, Dock.Right);
            return e;
        }
        // Right side, added right-to-left: Undo and Delete as icons, Copy as a link, Save the only filled (blue) button.
        bar.Children.Add(Right(Brand.Primary("Save", "Save (Ctrl+S); Save As: Ctrl+Shift+S", Save), 14));
        bar.Children.Add(Right(Brand.Link("Copy", "Copy image (Ctrl+C)", CopyImage), 14));
        bar.Children.Add(Right(Brand.Plain(Icons.Trash(), "Move the shot to the Recycle Bin and close (Ctrl+D)", DeleteShot), 4));
        bar.Children.Add(Right(Brand.Plain(Icons.Undo(), "Undo (Ctrl+Z)", surface.Undo), 4));

        // ED-02 / ED-04: solid backdrop (tinted ink), shot centred, zoom 10–400 % with Ctrl+wheel.
        var stage = new Grid { Margin = new Thickness(24), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, LayoutTransform = zoom };
        stage.Children.Add(surface);
        scroll.Content = stage;
        scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.Background = Brand.B(Brand.Backdrop);
        scroll.PreviewMouseWheel += (_, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
            SetZoom(zoom.ScaleX * (e.Delta > 0 ? 1.1 : 1 / 1.1));
            e.Handled = true;
        };

        var root = new DockPanel();
        var top = new Border { Child = bar, Background = Brushes.White, BorderBrush = Brand.B(Brand.Rule), BorderThickness = new Thickness(0, 0, 0, 1) };
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        var statusLine = new Border { Child = status, Background = Brand.B(Brand.Ink), Height = StatusHeight, Padding = new Thickness(14, 0, 14, 0) };
        DockPanel.SetDock(statusLine, Dock.Bottom);
        root.Children.Add(statusLine);
        root.Children.Add(scroll);
        Content = root;
        surface.ToolChanged += UpdateStatus;
        SyncTool();
    }

    private const double StatusHeight = 26;

    private void SelectWidth(int index)
    {
        for (var i = 0; i < widths.Length; i++) widths[i].IsChecked = i == index;
    }

    /// <summary>ED-23: shows the width as chosen and restyles the selected mark (click on a width, or T).</summary>
    private void ApplyWidth(int index)
    {
        SelectWidth(index);
        var w = Tools.WidthSteps[index];
        if (surface.LineWidth == w) return;
        surface.LineWidth = w;
        surface.UpdateSelection(m => m with { Width = w });
    }

    private void SetZoom(double z)
    {
        z = Math.Clamp(z, 0.1, 4);
        zoom.ScaleX = zoom.ScaleY = z;
        surface.ViewScale = z;
        UpdateStatus();
    }

    /// <summary>ED-35: "1440 × 900 px   100 %   PNG   Pictures\Slyy Shot", plus the crop hint while cropping.</summary>
    private void UpdateStatus()
    {
        var (w, h) = surface.VisiblePixels;
        var folder = IOPath.GetDirectoryName(path) ?? "";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 0 && folder.StartsWith(home + IOPath.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) folder = folder[(home.Length + 1)..];
        var parts = new List<string> { $"{w} × {h} px", $"{Math.Round(zoom.ScaleX * 100)} %", IOPath.GetExtension(path).TrimStart('.').ToUpperInvariant(), folder };
        if (surface.Tool == Tool.Crop) parts.Add("Enter applies · Esc cancels");
        status.Text = string.Join("    ", parts.Where(p => p.Length > 0));
    }

    /// <summary>ED-02 / ED-03: fit into 85 % of the work area (≤ 100 %), cascade from the newest editor, else centred.</summary>
    private void ShowPlaced()
    {
        var work = SystemParameters.WorkArea;
        const double barHeight = 53 + StatusHeight, chrome = 40; // toolbar + rule + status line
        var img = new Size(surface.Image.Width + 48, surface.Image.Height + 48); // shot + stage margin
        var fit = Math.Min(1, Math.Min(work.Width * 0.85 / Math.Max(img.Width, 1), (work.Height * 0.85 - barHeight - chrome) / Math.Max(img.Height, 1)));
        Width = Math.Max(640, img.Width * fit + 24);
        Height = Math.Max(360, img.Height * fit + barHeight + chrome);
        SetZoom(fit);
        var previous = Editors.LastOrDefault(e => e != this && e.IsVisible);
        if (previous is not null)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Math.Min(previous.Left + 24, work.Right - Width);
            Top = Math.Min(previous.Top + 24, work.Bottom - Height);
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Show();
        Placement.Front(this);
        surface.Focus();
    }

    private void UpdateTitle()
    {
        Title = IOPath.GetFileName(path) + (IsDirty ? " *" : ""); // ED-05
        UpdateStatus(); // size (resize, crop) and folder (rename, save as) live there
    }

    private void SyncTool()
    {
        foreach (var (t, b) in toolButtons) b.IsChecked = t == surface.Tool;
    }

    private static int NearestWidth(double w)
    {
        var steps = Tools.WidthSteps;
        return Enumerable.Range(0, steps.Length).OrderBy(i => Math.Abs(steps[i] - w)).First();
    }

    private void ShowColor(Color c)
    {
        colorFace.Fill = Colours.Brush(c);
        colorFace.Stroke = Colours.Brush(Colors.Black, 0.3);
        surface.Color = c;
    }

    private void ShowColorMenu()
    {
        var menu = new ContextMenu { PlacementTarget = colorButton, Placement = PlacementMode.Bottom };
        foreach (var (name, rgb) in Palette.Colors)
        {
            var c = Colours.Of(rgb);
            var item = new MenuItem
            {
                Header = name,
                Icon = new Rectangle { Width = 14, Height = 14, RadiusX = 3, RadiusY = 3, Fill = Colours.Brush(c), Stroke = Colours.Brush(Colors.Black, 0.3) },
                IsCheckable = false,
                FontWeight = c == surface.Color ? FontWeights.Bold : FontWeights.Normal, // the current colour
            };
            item.Click += (_, _) =>
            {
                ShowColor(c);
                surface.UpdateSelection(m => m with { Color = c });
                surface.Focus();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    // ---------------------------------------------------------------- keys

    private void OnKeys(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = Keyboard.Modifiers;
        var ctrl = mods == ModifierKeys.Control;
        var ctrlShift = mods == (ModifierKeys.Control | ModifierKeys.Shift);
        Action? command = null;
        if (ctrl && key == Key.S) command = Save;
        else if (ctrlShift && key == Key.S) command = SaveAs;
        else if (ctrlShift && key == Key.R) command = ResizeImage;
        else if (ctrl && key == Key.D) command = DeleteShot;
        else if (ctrl && key == Key.W) command = Close;
        else if (mods == ModifierKeys.None && key == Key.F2) command = Rename;
        if (command is not null) { e.Handled = true; command(); return; } // every command first places a typed text

        if (surface.IsTyping) return; // Ctrl+C / V / X / A / Z and letters belong to the text field
        if (ctrl && key == Key.Z) { surface.Undo(); e.Handled = true; }
        else if (ctrl && key == Key.C) { CopyImage(); e.Handled = true; }
        else if (mods == ModifierKeys.None && key == Key.T) // ED-23: T cycles Thin > Medium > Thick (Text is E)
        {
            ApplyWidth((NearestWidth(surface.LineWidth) + 1) % Tools.WidthSteps.Length);
            e.Handled = true;
        }
        else if (mods == ModifierKeys.None && surface.HandleKey(key)) e.Handled = true;
    }

    // ---------------------------------------------------------------- commands

    /// <summary>ED-26: what is on screen, to the clipboard, no file; copy sound.</summary>
    private void CopyImage()
    {
        var (bmp, png) = surface.Render(surface.CopyArea);
        ClipboardWriter.Copy(bmp, png, null);
        Sounds.Copy();
    }

    /// <summary>ED-27: PNG in place, other types via Save As.</summary>
    private void Save()
    {
        surface.FinishText();
        if (CanSaveInPlace) Write(path); else SaveAs();
    }

    /// <summary>ED-28: PNG only, "&lt;name&gt;-edited.png" in the same folder.</summary>
    private void SaveAs()
    {
        surface.FinishText();
        var d = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "PNG image|*.png",
            DefaultExt = ".png",
            InitialDirectory = IOPath.GetDirectoryName(path),
            FileName = FileNames.EditedName(IOPath.GetFileName(path)),
        };
        if (d.ShowDialog(this) == true) Write(d.FileName);
    }

    private bool Write(string target)
    {
        try
        {
            var (bmp, png) = surface.Render(surface.Crop);
            Images.WriteAtomic(target, png);
            path = IOPath.GetFullPath(target);
            savedChangeCount = surface.ChangeCount;
            UpdateTitle();
            if (Settings.Data.CopyToClipboard) ClipboardWriter.Copy(bmp, png, path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Alert.Info("Save failed", e.Message);
            return false;
        }
    }

    /// <summary>ED-29: percentage 1–400, default 75 then the last used.</summary>
    private void ResizeImage()
    {
        surface.FinishText();
        var (w, h) = surface.PixelSize;
        var field = new TextBox { Text = Settings.Data.ResizePercent.ToString(System.Globalization.CultureInfo.InvariantCulture), Width = 64, TextAlignment = TextAlignment.Right };
        var extra = new StackPanel { Orientation = Orientation.Horizontal, Children = { field, new TextBlock { Text = " %", VerticalAlignment = VerticalAlignment.Center } } };
        if (Alert.Show("Resize Image", $"Now {w} × {h} px. Arrows, boxes, text and numbers scale along (1–400%).", new[] { "Resize", "Cancel" }, extra, owner: this) != 0) return;
        var text = field.Text.Replace("%", "").Trim();
        if (!int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.CurrentCulture, out var percent) || percent < 1 || percent > 400)
        {
            Sounds.Beep();
            return;
        }
        Settings.Change(s => s.ResizePercent = percent);
        surface.Resize(percent / 100.0);
        surface.Focus();
    }

    /// <summary>ED-30: Recycle Bin, trash sound, close without prompt, the next editor takes focus.</summary>
    private void DeleteShot()
    {
        surface.FinishText();
        var old = path;
        if (!File.Exists(old) || !Native.Recycle(old))
        {
            Alert.Info("Cannot delete", old);
            return;
        }
        Sounds.Trash();
        Deleted?.Invoke(old);
        var i = Editors.IndexOf(this);
        var next = Editors.Skip(i + 1).Concat(Editors.Take(Math.Max(i, 0))).FirstOrDefault(e => e.IsVisible);
        closingWithoutPrompt = true;
        Close();
        if (next is not null) Placement.Front(next);
    }

    /// <summary>ED-31 (F2): new name, extension kept; exists: refused; case-only change allowed.</summary>
    private void Rename()
    {
        surface.FinishText();
        var name = IOPath.GetFileName(path);
        var field = new TextBox { Text = IOPath.GetFileNameWithoutExtension(path), Width = 240 };
        var extra = new StackPanel { Orientation = Orientation.Horizontal, Children = { field, new TextBlock { Text = " " + IOPath.GetExtension(path), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Gray } } };
        if (Alert.Show("Rename", "", new[] { "Rename", "Cancel" }, extra, owner: this) != 0) return;
        var target = FileNames.RenameTarget(name, field.Text);
        if (target is null) return;
        var dir = IOPath.GetDirectoryName(path)!;
        var newPath = IOPath.Combine(dir, target);
        var caseOnly = string.Equals(newPath, path, StringComparison.OrdinalIgnoreCase);
        if (!caseOnly && File.Exists(newPath)) { Alert.Info("Cannot rename", $"\"{target}\" already exists in this folder."); return; }
        try { File.Move(path, newPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Alert.Info("Cannot rename", e.Message); return; }
        var old = path;
        path = newPath;
        UpdateTitle();
        Renamed?.Invoke(old, newPath);
    }

    /// <summary>ED-32: unsaved changes: Save / Cancel / Don't Save.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        surface.FinishText();
        if (closingWithoutPrompt || !IsDirty) return;
        var choice = Alert.Show($"Save changes to {IOPath.GetFileName(path)}?", "", new[] { "Save", "Cancel", "Don't Save" }, lastIsCancel: false, owner: this);
        switch (choice)
        {
            case 0:
                if (CanSaveInPlace) { if (!Write(path)) e.Cancel = true; }
                else { e.Cancel = true; Dispatcher.BeginInvoke(SaveAs); }
                break;
            case 2:
                break;
            default:
                e.Cancel = true;
                break;
        }
    }
}

/// <summary>Toolbar icons: small vector drawings (16 × 16), no icon font needed.</summary>
internal static class Icons
{
    /// <summary>Paths take the Foreground of the button they sit in (white on the blue active tool, ED-34).</summary>
    private static Path P(string data, bool fill = false, double stroke = 1.6, double opacity = 1)
    {
        var p = new Path
        {
            Data = Geometry.Parse(data),
            StrokeThickness = stroke,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Opacity = opacity,
        };
        var fg = new System.Windows.Data.Binding(nameof(Control.Foreground))
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ButtonBase), 1),
        };
        p.SetBinding(fill ? Shape.FillProperty : Shape.StrokeProperty, fg);
        return p;
    }

    public static UIElement Trash()
    {
        var c = new Canvas { Width = 16, Height = 16 };
        c.Children.Add(P("M2,4 H14 M6,4 V2 H10 V4 M3.5,4 L4.5,14.5 H11.5 L12.5,4"));
        return new Viewbox { Child = c, Width = 16, Height = 16, Margin = new Thickness(10) };
    }

    public static UIElement Undo()
    {
        var c = new Canvas { Width = 16, Height = 16 };
        c.Children.Add(P("M5,3 L2,6 L5,9 M2,6 H10 A4,4 0 0 1 10,14 H7"));
        return new Viewbox { Child = c, Width = 16, Height = 16, Margin = new Thickness(10) };
    }

    public static UIElement For(Tool t)
    {
        var c = new Canvas { Width = 16, Height = 16 };
        void Add(UIElement e) => c.Children.Add(e);
        switch (t)
        {
            case Tool.Move: Add(P("M8,0 L11,3 H9 V7 H13 V5 L16,8 L13,11 V9 H9 V13 H11 L8,16 L5,13 H7 V9 H3 V11 L0,8 L3,5 V7 H7 V3 H5 Z", fill: true)); break;
            case Tool.Arrow: Add(P("M3,13 L11,5")); Add(P("M14,2 L7,3.5 L12.5,9 Z", fill: true)); break;
            case Tool.Line: Add(P("M3,13 L13,3")); break;
            case Tool.Box: Add(P("M2,3 H14 V13 H2 Z")); break;
            case Tool.Ellipse: Add(P("M1.5,8 A6.5,5.5 0 1 1 14.5,8 A6.5,5.5 0 1 1 1.5,8 Z")); break;
            case Tool.Highlight: Add(P("M1,5 H15 V11 H1 Z", fill: true, opacity: 0.45)); break;
            case Tool.Text: Add(P("M2,2 H14 V5 H12.5 V3.5 H9 V13 H10.5 V14.5 H5.5 V13 H7 V3.5 H3.5 V5 H2 Z", fill: true)); break;
            case Tool.Number: Add(P("M1.5,8 A6.5,6.5 0 1 1 14.5,8 A6.5,6.5 0 1 1 1.5,8 Z", stroke: 1.3)); Add(P("M6.5,6 L8.5,4.5 V11.5")); break;
            case Tool.Check: Add(P("M1.5,8 A6.5,6.5 0 1 1 14.5,8 A6.5,6.5 0 1 1 1.5,8 Z", stroke: 1.3)); Add(P("M5,8.5 L7,10.5 L11,5.5")); break;
            case Tool.Cross: Add(P("M1.5,8 A6.5,6.5 0 1 1 14.5,8 A6.5,6.5 0 1 1 1.5,8 Z", stroke: 1.3)); Add(P("M5.5,5.5 L10.5,10.5 M10.5,5.5 L5.5,10.5")); break;
            case Tool.Pixelate:
                Add(P("M1,1 H5 V5 H1 Z M11,1 H15 V5 H11 Z M6,6 H10 V10 H6 Z M1,11 H5 V15 H1 Z M11,11 H15 V15 H11 Z", fill: true));
                Add(P("M6,1 H10 V5 H6 Z M1,6 H5 V10 H1 Z M11,6 H15 V10 H11 Z M6,11 H10 V15 H6 Z", fill: true, opacity: 0.4));
                break;
            case Tool.Blur: Add(P("M8,1.5 C8,1.5 3,7.5 3,10.5 A5,5 0 0 0 13,10.5 C13,7.5 8,1.5 8,1.5 Z")); Add(P("M8,1.5 C8,1.5 3,7.5 3,10.5 A5,5 0 0 0 8,15.5 Z", fill: true, opacity: 0.6)); break;
            case Tool.Crop: Add(P("M4,1 V12 H15 M1,4 H12 V15")); break;
        }
        return new Viewbox { Child = c, Width = 16, Height = 16 };
    }
}
