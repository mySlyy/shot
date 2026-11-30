using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SlyyShot.Editor;

/// <summary>Editor tools (spec ED-10..ED-21), in toolbar order, with their keys.</summary>
public enum Tool { Move, Arrow, Box, Ellipse, Highlight, Text, Number, Check, Cross, Pixelate, Blur, Crop }

internal static class Tools
{
    public static readonly Tool[] All = (Tool[])Enum.GetValues(typeof(Tool));

    public static (string Title, char Key) Info(Tool t) => t switch
    {
        Tool.Move => ("Move (V)", 'V'),
        Tool.Arrow => ("Arrow (A)", 'A'),
        Tool.Box => ("Box (R)", 'R'),
        Tool.Ellipse => ("Ellipse (O)", 'O'),
        Tool.Highlight => ("Highlight (H)", 'H'),
        Tool.Text => ("Text (T)", 'T'),
        Tool.Number => ("Number (N)", 'N'),
        Tool.Check => ("Accept ✓ (Y)", 'Y'),
        Tool.Cross => ("Refuse ✗ (W)", 'W'),
        Tool.Pixelate => ("Pixelate (X)", 'X'),
        Tool.Blur => ("Blur (B)", 'B'),
        Tool.Crop => ("Crop (C)", 'C'),
        _ => (t.ToString(), ' '),
    };

    /// <summary>Thin / Medium / Thick (ED-23).</summary>
    public static readonly double[] WidthSteps = { 2, 4, 8 };
}

public enum MarkKind { Arrow, Box, Ellipse, Highlight, Text, Number, Stamp, Pixelate, Blur }

/// <summary>
/// One annotation, in image DIP coordinates (y down). Kept as a vector (movable, recolourable, undoable)
/// until flattened on Save / Copy. Width = Thin/Medium/Thick step; Scale follows Resize Image (new marks: 1).
/// </summary>
public sealed record Mark
{
    public MarkKind Kind { get; init; }
    public Color Color { get; init; }
    public double Width { get; init; } = 4;
    public double Scale { get; init; } = 1;
    /// <summary>Arrow start / text top-left / badge centre.</summary>
    public Point A { get; init; }
    /// <summary>Arrow tip.</summary>
    public Point B { get; init; }
    /// <summary>Box, ellipse, highlight, pixelate, blur.</summary>
    public Rect R { get; init; }
    public string Text { get; init; } = "";
    public int Number { get; init; }
    /// <summary>Stamp: true = accept ✓, false = refuse ✗.</summary>
    public bool Accept { get; init; }

    public double LineWidth => Width * Scale;
    public double FontSize => FontSizeFor(Width) * Scale;

    /// <summary>Text and number size for a width step: 12 + width × 4 (as the Mac app).</summary>
    public static double FontSizeFor(double width) => 12 + width * 4;

    public Mark Scaled(double s) => this with
    {
        A = new Point(A.X * s, A.Y * s),
        B = new Point(B.X * s, B.Y * s),
        R = new Rect(R.X * s, R.Y * s, R.Width * s, R.Height * s),
        Scale = Scale * s,
    };

    public Mark Offset(double dx, double dy) => this with
    {
        A = new Point(A.X + dx, A.Y + dy),
        B = new Point(B.X + dx, B.Y + dy),
        R = new Rect(R.X + dx, R.Y + dy, R.Width, R.Height),
    };

    /// <summary>Kept after a drag only if it is more than a click.</summary>
    public bool IsMeaningful => Kind switch
    {
        MarkKind.Arrow => (B - A).Length > 4,
        MarkKind.Text => Text.Length > 0,
        MarkKind.Number or MarkKind.Stamp => true,
        _ => R.Width > 3 && R.Height > 3,
    };

    public Rect Bounds => Kind switch
    {
        MarkKind.Arrow => new Rect(A, B),
        MarkKind.Text => new Rect(A, MarkRenderer.TextSize(this)),
        MarkKind.Number => MarkRenderer.Badge(this).Rect,
        MarkKind.Stamp => MarkRenderer.StampRect(this),
        _ => R,
    };

    /// <summary>Whether a click at `p` grabs this mark (generous tolerance; boxes and ellipses by their outline).</summary>
    public bool Contains(Point p)
    {
        var tol = Math.Max(6, LineWidth);
        switch (Kind)
        {
            case MarkKind.Arrow:
                return DistanceToSegment(p, A, B) <= tol;
            case MarkKind.Box:
            {
                var outer = R; outer.Inflate(tol, tol);
                var inner = R; inner.Inflate(-tol, -tol);
                return outer.Contains(p) && (inner.IsEmpty || !inner.Contains(p));
            }
            case MarkKind.Ellipse:
            {
                if (R.Width <= 0 || R.Height <= 0) return false;
                var c = new Point(R.X + R.Width / 2, R.Y + R.Height / 2);
                var rx = R.Width / 2; var ry = R.Height / 2;
                var d = Math.Sqrt(Math.Pow((p.X - c.X) / rx, 2) + Math.Pow((p.Y - c.Y) / ry, 2)); // 1 = on the outline
                return Math.Abs(d - 1) * Math.Min(rx, ry) <= tol;
            }
            default:
            {
                var b = Bounds; b.Inflate(4, 4);
                return b.Contains(p);
            }
        }
    }

    private static double DistanceToSegment(Point p, Point a, Point b)
    {
        var ab = b - a;
        var len2 = ab.LengthSquared;
        if (len2 == 0) return (p - a).Length;
        var t = Math.Clamp(Vector.Multiply(p - a, ab) / len2, 0, 1);
        return (p - (a + t * ab)).Length;
    }
}

/// <summary>Draws marks (screen and export share it, so what you see is what is saved).</summary>
internal static class MarkRenderer
{
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public static FormattedText Format(string text, double size, Brush brush, double pixelsPerDip = 1) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Bold, size, brush, pixelsPerDip);

    public static Size TextSize(Mark m)
    {
        var f = Format(m.Text.Length == 0 ? " " : m.Text, m.FontSize, Brushes.Black);
        return new Size(f.WidthIncludingTrailingWhitespace, f.Height);
    }

    /// <summary>Number badge (ED-16): pill for more than one digit; size follows the text size.</summary>
    public static (Rect Rect, FormattedText Text) Badge(Mark m, double pixelsPerDip = 1)
    {
        var text = Format(m.Number.ToString(CultureInfo.InvariantCulture), m.FontSize * 0.72,
            Contrast(m.Color), pixelsPerDip);
        var h = Math.Ceiling(m.FontSize * 0.72 * 1.6);
        var w = Math.Max(h, text.Width + h * 0.6);
        return (new Rect(m.A.X - w / 2, m.A.Y - h / 2, w, h), text);
    }

    /// <summary>Accept / refuse badge (ED-17/18): a circle as tall as a number badge.</summary>
    public static Rect StampRect(Mark m)
    {
        var d = Math.Ceiling(m.FontSize * 0.72 * 1.6);
        return new Rect(m.A.X - d / 2, m.A.Y - d / 2, d, d);
    }

    /// <summary>Black or white by WCAG contrast (ED-24).</summary>
    public static Brush Contrast(Color c) =>
        Core.Contrast.WhiteTextOn(Colours.Of(c)) ? Brushes.White : Brushes.Black;

    /// <summary>The shot (always opaque), then the marks. `filtered` gives the pixelated / blurred copy for a kind.</summary>
    public static void Render(DrawingContext dc, ImageSource image, Rect full, System.Collections.Generic.IEnumerable<Mark> marks,
        Func<MarkKind, ImageSource?> filtered, double pixelsPerDip)
    {
        dc.DrawImage(image, full);
        foreach (var m in marks) Draw(dc, m, full, filtered, pixelsPerDip);
    }

    public static void Draw(DrawingContext dc, Mark m, Rect full, Func<MarkKind, ImageSource?> filtered, double pixelsPerDip)
    {
        var brush = Colours.Brush(m.Color);
        switch (m.Kind)
        {
            case MarkKind.Arrow:
            {
                var v = m.B - m.A;
                var angle = Math.Atan2(v.Y, v.X);
                var head = Math.Max(12, m.Width * 4) * m.Scale;
                var shaftEnd = new Point(m.B.X - Math.Cos(angle) * head * 0.8, m.B.Y - Math.Sin(angle) * head * 0.8);
                var pen = new Pen(brush, m.LineWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(pen, m.A, shaftEnd);
                var tip = new StreamGeometry();
                using (var g = tip.Open())
                {
                    g.BeginFigure(m.B, true, true);
                    g.LineTo(new Point(m.B.X - head * Math.Cos(angle - Math.PI / 7), m.B.Y - head * Math.Sin(angle - Math.PI / 7)), false, false);
                    g.LineTo(new Point(m.B.X - head * Math.Cos(angle + Math.PI / 7), m.B.Y - head * Math.Sin(angle + Math.PI / 7)), false, false);
                }
                tip.Freeze();
                dc.DrawGeometry(brush, null, tip);
                break;
            }
            case MarkKind.Box:
                dc.DrawRoundedRectangle(null, new Pen(brush, m.LineWidth), m.R, 3 * m.Scale, 3 * m.Scale);
                break;
            case MarkKind.Ellipse:
                dc.DrawEllipse(null, new Pen(brush, m.LineWidth), new Point(m.R.X + m.R.Width / 2, m.R.Y + m.R.Height / 2), m.R.Width / 2, m.R.Height / 2);
                break;
            case MarkKind.Highlight:
                dc.DrawRectangle(Colours.Brush(m.Color, 0.35), null, m.R);
                break;
            case MarkKind.Text:
            {
                // Soft dark shadow lifts the text off any background (Mac: shadow 60%, blur 3).
                var shadow = Format(m.Text, m.FontSize, Colours.Brush(Colors.Black, 0.45), pixelsPerDip);
                foreach (var (dx, dy) in new[] { (0.0, 1.0), (1.0, 1.0), (-0.5, 1.5) })
                    dc.DrawText(shadow, new Point(m.A.X + dx * m.Scale, m.A.Y + dy * m.Scale));
                dc.DrawText(Format(m.Text, m.FontSize, brush, pixelsPerDip), m.A);
                break;
            }
            case MarkKind.Number:
            {
                var (rect, text) = Badge(m, pixelsPerDip);
                FillBadge(dc, rect, m, brush);
                dc.DrawText(text, new Point(rect.X + (rect.Width - text.Width) / 2, rect.Y + (rect.Height - text.Height) / 2));
                break;
            }
            case MarkKind.Stamp:
            {
                var r = StampRect(m);
                FillBadge(dc, r, m, brush);
                var u = r.Width / 2;
                Point At(double x, double y) => new(r.X + u + x * u, r.Y + u + y * u);
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    if (m.Accept)
                    {
                        c.BeginFigure(At(-0.45, -0.02), false, false);
                        c.LineTo(At(-0.14, 0.30), true, true);
                        c.LineTo(At(0.44, -0.32), true, true);
                    }
                    else
                    {
                        c.BeginFigure(At(-0.32, -0.32), false, false);
                        c.LineTo(At(0.32, 0.32), true, false);
                        c.BeginFigure(At(-0.32, 0.32), false, false);
                        c.LineTo(At(0.32, -0.32), true, false);
                    }
                }
                g.Freeze();
                var pen = new Pen(Contrast(m.Color), u * 0.24) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                dc.DrawGeometry(null, pen, g);
                break;
            }
            case MarkKind.Pixelate:
            case MarkKind.Blur:
                // Replaces the pixels (drawn over the opaque shot): the area shows the filtered copy, black if the filter failed.
                dc.PushClip(new RectangleGeometry(m.R));
                var src = filtered(m.Kind);
                if (src is not null) dc.DrawImage(src, full); else dc.DrawRectangle(Brushes.Black, null, m.R);
                dc.Pop();
                break;
        }
    }

    /// <summary>Filled badge with a soft shadow that lifts it off similar backgrounds.</summary>
    private static void FillBadge(DrawingContext dc, Rect r, Mark m, Brush fill)
    {
        var shadow = r;
        shadow.Offset(0, 1 * m.Scale);
        shadow.Inflate(0.8 * m.Scale, 0.8 * m.Scale);
        dc.DrawRoundedRectangle(Colours.Brush(Colors.Black, 0.30), null, shadow, shadow.Height / 2, shadow.Height / 2);
        dc.DrawRoundedRectangle(fill, null, r, r.Height / 2, r.Height / 2);
    }
}

/// <summary>Pixelate / blur copies of the whole shot (ED-19, ED-20), at its pixel size, edges clamped.</summary>
internal static class Filters
{
    /// <summary>Blocks of max(8, width / 100) px, each the average of its pixels.</summary>
    public static System.Windows.Media.Imaging.BitmapSource Pixelate(System.Windows.Media.Imaging.BitmapSource img)
    {
        int w = img.PixelWidth, h = img.PixelHeight;
        var px = Images.Bgra(img);
        var block = Math.Max(8, w / 100);
        for (var by = 0; by < h; by += block)
        for (var bx = 0; bx < w; bx += block)
        {
            int ex = Math.Min(bx + block, w), ey = Math.Min(by + block, h);
            long b = 0, g = 0, r = 0, n = 0;
            for (var y = by; y < ey; y++)
            for (var x = bx; x < ex; x++)
            {
                var i = (y * w + x) * 4;
                b += px[i]; g += px[i + 1]; r += px[i + 2]; n++;
            }
            for (var y = by; y < ey; y++)
            for (var x = bx; x < ex; x++)
            {
                var i = (y * w + x) * 4;
                px[i] = (byte)(b / n); px[i + 1] = (byte)(g / n); px[i + 2] = (byte)(r / n); px[i + 3] = 255;
            }
        }
        return Images.FromBgra(px, w, h, img.DpiX, img.DpiY);
    }

    /// <summary>Strong Gaussian blur (σ = max(12, width / 100) px) as three box blurs: text underneath is unreadable.</summary>
    public static System.Windows.Media.Imaging.BitmapSource Blur(System.Windows.Media.Imaging.BitmapSource img)
    {
        int w = img.PixelWidth, h = img.PixelHeight;
        var px = Images.Bgra(img);
        var sigma = Math.Max(12, w / 100.0);
        var tmp = new byte[px.Length];
        foreach (var box in Boxes(sigma, 3))
        {
            var r = (box - 1) / 2;
            BoxH(px, tmp, w, h, r);
            BoxV(tmp, px, w, h, r);
        }
        for (var i = 3; i < px.Length; i += 4) px[i] = 255;
        return Images.FromBgra(px, w, h, img.DpiX, img.DpiY);
    }

    /// <summary>Box sizes whose repeated application approximates a Gaussian of `sigma`.</summary>
    private static int[] Boxes(double sigma, int n)
    {
        var wIdeal = Math.Sqrt(12 * sigma * sigma / n + 1);
        var wl = (int)Math.Floor(wIdeal);
        if (wl % 2 == 0) wl--;
        var wu = wl + 2;
        var mIdeal = (12 * sigma * sigma - n * wl * wl - 4 * n * wl - 3 * n) / (-4.0 * wl - 4);
        var m = (int)Math.Round(mIdeal);
        var sizes = new int[n];
        for (var i = 0; i < n; i++) sizes[i] = i < m ? wl : wu;
        return sizes;
    }

    private static void BoxH(byte[] src, byte[] dst, int w, int h, int r)
    {
        var div = 2 * r + 1;
        for (var y = 0; y < h; y++)
        {
            var row = y * w;
            for (var c = 0; c < 3; c++)
            {
                long acc = 0;
                for (var k = -r; k <= r; k++) acc += src[(row + Math.Clamp(k, 0, w - 1)) * 4 + c];
                for (var x = 0; x < w; x++)
                {
                    dst[(row + x) * 4 + c] = (byte)(acc / div);
                    acc += src[(row + Math.Min(x + r + 1, w - 1)) * 4 + c] - src[(row + Math.Max(x - r, 0)) * 4 + c];
                }
            }
        }
    }

    private static void BoxV(byte[] src, byte[] dst, int w, int h, int r)
    {
        var div = 2 * r + 1;
        for (var x = 0; x < w; x++)
        for (var c = 0; c < 3; c++)
        {
            long acc = 0;
            for (var k = -r; k <= r; k++) acc += src[(Math.Clamp(k, 0, h - 1) * w + x) * 4 + c];
            for (var y = 0; y < h; y++)
            {
                dst[(y * w + x) * 4 + c] = (byte)(acc / div);
                acc += src[(Math.Min(y + r + 1, h - 1) * w + x) * 4 + c] - src[(Math.Max(y - r, 0) * w + x) * 4 + c];
            }
        }
    }
}
