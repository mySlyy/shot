using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SlyyShot.Editor;

/// <summary>
/// The shot with its marks (spec 005): drawing, selection, move, text typed in place, crop, undo, resize, export.
/// Coordinates are image DIPs (the bitmap's DPI maps them to pixels), like points on the Mac.
/// </summary>
internal sealed class EditorSurface : Canvas
{
    public BitmapSource Image { get; private set; }
    private readonly List<Mark> marks = new();
    private readonly Stack<(List<Mark> Marks, Rect? Crop, BitmapSource Image)> undo = new();
    private BitmapSource? pixelated, blurred;
    private bool blurFailed, pixelateFailed;

    private Mark? draft;
    private Rect? draftCrop;
    private Point start;
    private (int Index, List<Mark> Original)? moving;
    /// <summary>Handle drag (ED-36): mark index, handle index, marks as they were (undo, and the drag's base).</summary>
    private (int Index, int Handle, List<Mark> Original)? resizing;
    private int? selected;

    // text typed in place
    private TextBox? textField;
    private int? editingIndex;
    private double textScale = 1;
    private bool textCancelled;
    /// <summary>TextBox inner offset: its text starts this far right / down of its top-left (border 1 + text margin 2).</summary>
    private static readonly Vector FieldInset = new(3, 1);

    public Rect? Crop { get; private set; }
    /// <summary>Editor zoom: the crop size tag keeps its on-screen size at any zoom (ED-34).</summary>
    public double ViewScale { get => viewScale; set { viewScale = Math.Max(value, 0.05); InvalidateVisual(); } }
    private double viewScale = 1;
    /// <summary>Pixel size of what Save writes: the applied crop, else the whole shot (status line, ED-35).</summary>
    public (int Width, int Height) VisiblePixels => Pixels(Crop ?? Full);
    private (int Width, int Height) Pixels(Rect r) =>
        ((int)Math.Round(r.Width * Image.PixelWidth / Math.Max(Image.Width, 1)), (int)Math.Round(r.Height * Image.PixelHeight / Math.Max(Image.Height, 1)));
    public int ChangeCount { get; private set; }
    public Tool Tool { get => tool; set { tool = value; draft = null; Cursor = CursorFor(value); ToolChanged?.Invoke(); InvalidateVisual(); } }
    private Tool tool = Tool.Arrow; // default tool (ED "Tools")
    public Color Color { get; set; } = Colours.Of(Core.Palette.Colors[0].Color);
    public double LineWidth { get; set; } = 4;

    public event Action? Changed;
    public event Action? ToolChanged;
    /// <summary>A mark was selected: its colour and width for the toolbar.</summary>
    public event Action<Mark>? MarkSelected;

    public EditorSurface(BitmapSource image)
    {
        Image = image;
        Focusable = true;
        FocusVisualStyle = null;
        Background = Brushes.Transparent; // hit-testable
        Cursor = CursorFor(tool);
        ClipToBounds = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    private static Cursor CursorFor(Tool t) => t switch { Tool.Move => Cursors.Arrow, Tool.Text => Cursors.IBeam, _ => Cursors.Cross };

    private Rect Full => new(0, 0, Image.Width, Image.Height);

    /// <summary>Crop selection big enough to use (Return not pressed yet).</summary>
    private Rect? PendingCrop => draftCrop is { Width: > 4, Height: > 4 } c ? c : null;

    /// <summary>Copy exports what is on screen: a pending selection wins over the applied crop (ED-26).</summary>
    public Rect? CopyArea => PendingCrop ?? Crop;

    public bool IsTyping => textField is not null;

    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        return new Size(Image.Width, Image.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (Crop is { } c) dc.PushClip(new RectangleGeometry(c)); // applied crop: outside transparent
        var visible = marks.Where((_, i) => i != editingIndex);
        if (draft is not null) visible = visible.Append(draft);
        MarkRenderer.Render(dc, Image, Full, visible, Filtered, ppd);
        if (Crop is not null) dc.Pop();
        if (selected is { } s && s < marks.Count && s != editingIndex)
        {
            var accent = new Pen(Brand.B(Brand.Accent), 1.5 / viewScale);
            dc.DrawRectangle(null, new Pen(accent.Brush, accent.Thickness) { DashStyle = new DashStyle(new double[] { 3, 2 }, 0) }, marks[s].Frame);
            if (tool != Tool.Crop) // ED-36: square white handles with a blue edge, same size at any zoom
            {
                var half = HandleSize / 2 / viewScale;
                foreach (var h in marks[s].Handles) dc.DrawRectangle(Brushes.White, accent, new Rect(h.X - half, h.Y - half, 2 * half, 2 * half));
            }
        }
        if (PendingCrop is { } p) // ED-34: outside dimmed in ink, dashed blue border, pixel size tag in blue
        {
            var outside = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(Crop ?? Full), new RectangleGeometry(p));
            dc.DrawGeometry(Colours.Brush(Brand.Ink, 0.55), null, outside);
            var stroke = 2 / viewScale;
            var inner = new Rect(p.X + stroke / 2, p.Y + stroke / 2, Math.Max(p.Width - stroke, 0), Math.Max(p.Height - stroke, 0));
            dc.DrawRectangle(null, new Pen(Brand.B(Brand.Accent), stroke) { DashStyle = new DashStyle(new double[] { 3, 2 }, 0) }, inner);
            DrawSizeTag(dc, p, ppd);
        }
    }

    /// <summary>"W × H" in pixels under the pending crop (above it, or inside, when there is no room).</summary>
    private void DrawSizeTag(DrawingContext dc, Rect c, double ppd)
    {
        var (w, h) = Pixels(c);
        var text = new FormattedText($"{w} × {h}", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Brand.Mono, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), 10 / viewScale, Brushes.White, ppd);
        double padX = 6 / viewScale, padY = 3 / viewScale, gap = 4 / viewScale;
        var tag = new Rect(c.X, c.Bottom + gap, text.Width + 2 * padX, text.Height + 2 * padY);
        if (tag.Bottom > Full.Bottom) tag.Y = c.Y - gap - tag.Height;
        if (tag.Y < Full.Top) tag.Y = c.Bottom - gap - tag.Height; // no room outside: inside, bottom left
        dc.DrawRectangle(Brand.B(Brand.Accent), null, tag);
        dc.DrawText(text, new Point(tag.X + padX, tag.Y + padY));
    }

    /// <summary>Filtered copies, made on first use.</summary>
    private ImageSource? Filtered(MarkKind kind)
    {
        try
        {
            if (kind == MarkKind.Blur && blurred is null && !blurFailed) blurred = Filters.Blur(Image);
            if (kind == MarkKind.Pixelate && pixelated is null && !pixelateFailed) pixelated = Filters.Pixelate(Image);
        }
        catch (Exception e) when (e is OutOfMemoryException or InvalidOperationException or NotSupportedException)
        {
            Log.Error("filter", e);
            if (kind == MarkKind.Blur) blurFailed = true; else pixelateFailed = true;
        }
        return kind == MarkKind.Blur ? blurred : pixelated;
    }

    // ---------------------------------------------------------------- editing

    private void Commit(Action change)
    {
        Snapshot();
        change();
        Touched();
    }

    private void Snapshot() => undo.Push((marks.ToList(), Crop, Image));

    private void Touched()
    {
        ChangeCount++;
        InvalidateVisual();
        Changed?.Invoke();
    }

    /// <summary>ED-25: one step back (marks, crop and image together).</summary>
    public void Undo()
    {
        FinishText();
        if (undo.Count == 0) { Sounds.Beep(); return; }
        var (m, c, img) = undo.Pop();
        marks.Clear();
        marks.AddRange(m);
        Crop = c;
        if (!ReferenceEquals(img, Image)) SetImage(img);
        selected = null;
        draftCrop = null;
        ChangeCount++;
        InvalidateVisual();
        Changed?.Invoke();
    }

    /// <summary>Colour / width change for the selected mark (undoable).</summary>
    public void UpdateSelection(Func<Mark, Mark> change)
    {
        if (textField is not null) { StyleField(); return; }
        if (selected is not { } i || i >= marks.Count) return;
        Commit(() => marks[i] = change(marks[i]));
    }

    private void DeleteSelection()
    {
        if (selected is not { } i || i >= marks.Count) return;
        Commit(() => marks.RemoveAt(i));
        selected = null;
    }

    /// <summary>Handle side on screen (DIPs at 100 % zoom); hits count up to 3 more around it.</summary>
    private const double HandleSize = 8;

    /// <summary>The selected mark's handle under `p` (ED-36), if any; none while cropping or typing.</summary>
    private int? HandleAt(Point p)
    {
        if (tool == Tool.Crop || textField is not null || selected is not { } i || i >= marks.Count) return null;
        var reach = (HandleSize / 2 + 3) / viewScale;
        var hs = marks[i].Handles;
        for (var j = hs.Length - 1; j >= 0; j--)
            if (Math.Abs(p.X - hs[j].X) <= reach && Math.Abs(p.Y - hs[j].Y) <= reach) return j;
        return null;
    }

    /// <summary>Resize cursor for a handle: diagonal for corners, horizontal / vertical for edge middles, move for arrow ends.</summary>
    private static Cursor HandleCursor(Mark m, int h) => m.HandleFraction(h) switch
    {
        null => Cursors.SizeAll,
        ({ } u, { } v) when u == 0.5 => Cursors.SizeNS,
        ({ } u, { } v) when v == 0.5 => Cursors.SizeWE,
        ({ } u, { } v) => u == v ? Cursors.SizeNWSE : Cursors.SizeNESW,
    };

    private int? HitMark(Point p)
    {
        for (var i = marks.Count - 1; i >= 0; i--) if (marks[i].Contains(p)) return i;
        return null;
    }

    /// <summary>Next number (ED-16): one above the highest on the shot, so a deleted badge never causes a duplicate.</summary>
    private int NextNumber => marks.Where(m => m.Kind == MarkKind.Number).Select(m => m.Number).DefaultIfEmpty(0).Max() + 1;

    private Point Clamp(Point p) => new(Math.Clamp(p.X, 0, Image.Width), Math.Clamp(p.Y, 0, Image.Height));

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (textField is not null && e.OriginalSource is DependencyObject d && IsInside(d, textField)) return; // clicks in the text field
        FinishText();
        Focus();
        start = Clamp(e.GetPosition(this));
        e.Handled = true;
        if (HandleAt(e.GetPosition(this)) is { } handle && selected is { } sel)
        {
            resizing = (sel, handle, marks.ToList());
            CaptureMouse();
            Mouse.OverrideCursor = HandleCursor(marks[sel], handle);
            return;
        }
        if (tool != Tool.Crop && HitMark(start) is { } i)
        {
            selected = i;
            moving = (i, marks.ToList());
            MarkSelected?.Invoke(marks[i]);
            CaptureMouse();
            Mouse.OverrideCursor = Cursors.SizeAll;
            InvalidateVisual();
            return;
        }
        selected = null;
        switch (tool)
        {
            case Tool.Number: // one click places the next number, centred on the click
                Commit(() => marks.Add(new Mark { Kind = MarkKind.Number, A = start, Number = NextNumber, Color = Color, Width = LineWidth }));
                return;
            case Tool.Check or Tool.Cross: // always green ✓ / red ✗ (recolourable afterwards)
                var accept = tool == Tool.Check;
                Commit(() => marks.Add(new Mark { Kind = MarkKind.Stamp, A = start, Accept = accept, Width = LineWidth,
                    Color = Colours.Of(accept ? Core.Palette.Accept : Core.Palette.Refuse) }));
                return;
            case Tool.Text:
                textScale = 1;
                editingIndex = null;
                OpenField("", new Point(start.X, start.Y - TextLineHeight() / 2) - FieldInset);
                return;
            case Tool.Move:
                InvalidateVisual();
                return;
        }
        CaptureMouse();
        InvalidateVisual();
    }

    private static bool IsInside(DependencyObject d, DependencyObject container)
    {
        for (var x = d; x is not null; x = VisualTreeHelper.GetParent(x)) if (x == container) return true;
        return false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured)
        {
            // Hover: resize cursor over a handle of the selected mark, else the tool's cursor.
            Cursor = HandleAt(e.GetPosition(this)) is { } h && selected is { } i ? HandleCursor(marks[i], h) : CursorFor(tool);
            return;
        }
        var p = Clamp(e.GetPosition(this));
        if (resizing is { } rs)
        {
            // Too small to keep (a click-sized box or arrow): stays at the last good size.
            if (rs.Original[rs.Index].Resized(rs.Handle, p) is { IsMeaningful: true } resized) marks[rs.Index] = resized;
            InvalidateVisual();
            return;
        }
        if (moving is { } m)
        {
            marks[m.Index] = m.Original[m.Index].Offset(p.X - start.X, p.Y - start.Y);
            InvalidateVisual();
            return;
        }
        var r = new Rect(start, p);
        draft = tool switch
        {
            Tool.Arrow => new Mark { Kind = MarkKind.Arrow, A = start, B = p, Color = Color, Width = LineWidth },
            Tool.Line => new Mark { Kind = MarkKind.Arrow, A = start, B = p, Color = Color, Width = LineWidth, Head = false },
            Tool.Box => new Mark { Kind = MarkKind.Box, R = r, Color = Color, Width = LineWidth },
            Tool.Ellipse => new Mark { Kind = MarkKind.Ellipse, R = r, Color = Color, Width = LineWidth },
            Tool.Highlight => new Mark { Kind = MarkKind.Highlight, R = r, Color = Color, Width = LineWidth },
            Tool.Pixelate => new Mark { Kind = MarkKind.Pixelate, R = r, Color = Color, Width = LineWidth },
            Tool.Blur => new Mark { Kind = MarkKind.Blur, R = r, Color = Color, Width = LineWidth },
            _ => null,
        };
        if (tool == Tool.Crop) draftCrop = Crop is { } c ? Rect.Intersect(r, c) : r;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        Mouse.OverrideCursor = null;
        var p = Clamp(e.GetPosition(this));
        if (resizing is { } rs)
        {
            resizing = null;
            if (marks[rs.Index] != rs.Original[rs.Index]) { undo.Push((rs.Original, Crop, Image)); Touched(); } // one undo step
            else InvalidateVisual();
            return;
        }
        if (moving is { } m)
        {
            moving = null;
            if ((p - start).Length > 0.5)
            {
                undo.Push((m.Original, Crop, Image));
                Touched();
            }
            else
            {
                marks.Clear();
                marks.AddRange(m.Original);
                InvalidateVisual();
                if (marks[m.Index].Kind == MarkKind.Text) EditText(m.Index); // plain click on text: edit it
            }
            return;
        }
        var d = draft;
        draft = null;
        if (tool != Tool.Crop && d is { IsMeaningful: true }) Commit(() => marks.Add(d));
        InvalidateVisual();
    }

    /// <summary>Canvas keys (ED "Tools"): tool letters, Delete, Return (crop), Esc.</summary>
    public bool HandleKey(Key key)
    {
        if (key is Key.Delete or Key.Back && selected is not null) { DeleteSelection(); return true; }
        if (key is Key.Enter or Key.Return && PendingCrop is { } c)
        {
            draftCrop = null;
            Commit(() => Crop = c);
            return true;
        }
        if (key == Key.Escape) // drop drafts, deselect, back to Move
        {
            draft = null;
            draftCrop = null;
            selected = null;
            Tool = Tool.Move;
            return true;
        }
        var letter = key >= Key.A && key <= Key.Z ? (char)('A' + (key - Key.A)) : '\0';
        foreach (var t in Tools.All)
            if (Tools.Info(t).Key == letter) { Tool = t; return true; }
        return false;
    }

    // ---------------------------------------------------------------- text

    private double TextSize => Mark.FontSizeFor(LineWidth) * textScale;
    private double TextLineHeight() => MarkRenderer.Format("Hg", TextSize, Brushes.Black).Height;

    private void OpenField(string text, Point topLeft)
    {
        textCancelled = false;
        textField = new TextBox
        {
            Text = text,
            AcceptsReturn = false, // Return places the text; Shift+Return inserts a line break (below)
            TextWrapping = TextWrapping.NoWrap,
            Background = Brushes.Transparent,
            BorderBrush = Colours.Brush(Colors.White, 0.7),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(0),
            MinWidth = 24,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = FontWeights.Bold,
            CaretBrush = Brushes.White,
        };
        StyleField();
        SetLeft(textField, topLeft.X);
        SetTop(textField, topLeft.Y);
        textField.PreviewKeyDown += FieldKey;
        textField.LostKeyboardFocus += (_, _) => FinishText();
        Children.Add(textField);
        textField.Focus();
        textField.CaretIndex = textField.Text.Length;
        InvalidateVisual();
    }

    /// <summary>Colour / size changes while typing go to the open textField.</summary>
    private void StyleField()
    {
        if (textField is null) return;
        textField.Foreground = Colours.Brush(Color);
        textField.FontSize = TextSize;
    }

    private void FieldKey(object sender, KeyEventArgs e)
    {
        if (textField is null) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Enter or Key.Return)
        {
            if ((Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Alt)) != 0)
            {
                // ED-15: Shift+Return (and Alt+Return) inserts a line break; the textField grows.
                var at = textField.SelectionStart;
                textField.SelectedText = "\n";
                textField.SelectionStart = at + 1;
                textField.SelectionLength = 0;
            }
            else FinishText();
            e.Handled = true;
        }
        else if (key == Key.Escape)
        {
            textCancelled = true;
            FinishText();
            e.Handled = true;
        }
    }

    /// <summary>Edit an existing text mark in place (hidden while its textField is open).</summary>
    private void EditText(int i)
    {
        var m = marks[i];
        editingIndex = i;
        textScale = m.Scale;
        Color = m.Color;
        LineWidth = m.Width;
        MarkSelected?.Invoke(m);
        OpenField(m.Text, m.A - FieldInset);
    }

    /// <summary>Ends text entry: places (or updates) the text unless cancelled or empty. Called before every command.</summary>
    public void FinishText()
    {
        if (textField is null) return;
        var f = textField;
        textField = null; // re-entrancy: LostKeyboardFocus fires during removal
        var text = f.Text.Replace("\r\n", "\n").TrimEnd('\n', '\r');
        var at = new Point(GetLeft(f), GetTop(f)) + FieldInset;
        var index = editingIndex;
        editingIndex = null;
        Children.Remove(f);
        if (!textCancelled)
        {
            if (index is { } i && i < marks.Count)
            {
                if (text.Length == 0) Commit(() => marks.RemoveAt(i));
                else if (text != marks[i].Text || marks[i].Color != Color || marks[i].Width != LineWidth)
                    Commit(() => marks[i] = marks[i] with { Text = text, Color = Color, Width = LineWidth });
            }
            else if (text.Length > 0)
                Commit(() => marks.Add(new Mark { Kind = MarkKind.Text, A = at, Text = text, Color = Color, Width = LineWidth, Scale = textScale }));
        }
        textCancelled = false;
        InvalidateVisual();
        Focus();
    }

    // ---------------------------------------------------------------- resize (ED-29)

    public (int W, int H) PixelSize => (Image.PixelWidth, Image.PixelHeight);

    /// <summary>Resamples the shot to `factor` (high quality, same DPI); marks and crop scale along; one undo step.</summary>
    public void Resize(double factor)
    {
        FinishText();
        var w = Math.Max(1, (int)Math.Round(Image.PixelWidth * factor));
        var h = Math.Max(1, (int)Math.Round(Image.PixelHeight * factor));
        var actual = (double)w / Image.PixelWidth; // after rounding to whole pixels, so marks land on the same content
        var dv = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
        using (var dc = dv.RenderOpen()) dc.DrawImage(Image, new Rect(0, 0, Image.Width * actual, Image.Height * ((double)h / Image.PixelHeight)));
        var rtb = new RenderTargetBitmap(w, h, Image.DpiX, Image.DpiY, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var resized = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
        resized.Freeze();
        Commit(() =>
        {
            for (var i = 0; i < marks.Count; i++) marks[i] = marks[i].Scaled(actual);
            if (Crop is { } c) Crop = new Rect(c.X * actual, c.Y * actual, c.Width * actual, c.Height * actual);
            SetImage(resized);
        });
    }

    private void SetImage(BitmapSource img)
    {
        Image = img;
        pixelated = blurred = null;
        pixelateFailed = blurFailed = false;
        InvalidateMeasure();
    }

    // ---------------------------------------------------------------- export (ED-33)

    /// <summary>The shot with all marks at its pixel size, cut to `area` (DIPs; null = whole), as PNG + bitmap.</summary>
    public (BitmapSource Bitmap, byte[] Png) Render(Rect? area)
    {
        FinishText();
        var dv = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
        using (var dc = dv.RenderOpen()) MarkRenderer.Render(dc, Image, Full, marks, Filtered, Image.DpiX / 96);
        var rtb = new RenderTargetBitmap(Image.PixelWidth, Image.PixelHeight, Image.DpiX, Image.DpiY, PixelFormats.Pbgra32);
        rtb.Render(dv);
        BitmapSource result = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
        if (area is { } a)
        {
            var sx = Image.DpiX / 96; var sy = Image.DpiY / 96;
            var x = Math.Clamp((int)Math.Round(a.X * sx), 0, Image.PixelWidth - 1);
            var y = Math.Clamp((int)Math.Round(a.Y * sy), 0, Image.PixelHeight - 1);
            var w = Math.Clamp((int)Math.Round(a.Right * sx), x + 1, Image.PixelWidth) - x;
            var h = Math.Clamp((int)Math.Round(a.Bottom * sy), y + 1, Image.PixelHeight) - y;
            result = new CroppedBitmap(result, new Int32Rect(x, y, w, h));
        }
        result.Freeze();
        return (result, Images.Png(result));
    }
}
