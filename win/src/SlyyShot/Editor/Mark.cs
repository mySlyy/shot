using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace SlyyShot.Editor;

/// <summary>Editor tools (spec ED-10..ED-21), in toolbar order, with their keys.</summary>
public enum Tool { Move, Arrow, Line, Box, Ellipse, Highlight, Text, Number, Check, Cross, Pixelate, Blur, Crop }

internal static class Tools
{
    public static readonly Tool[] All = (Tool[])Enum.GetValues(typeof(Tool));

    public static (string Title, char Key) Info(Tool t) => t switch
    {
        Tool.Move => ("Move (V)", 'V'),
        Tool.Arrow => ("Arrow (A)", 'A'),
        Tool.Line => ("Line (L)", 'L'),
        Tool.Box => ("Box (R)", 'R'),
        Tool.Ellipse => ("Ellipse (O)", 'O'),
        Tool.Highlight => ("Highlight (H)", 'H'),
        Tool.Text => ("Text (E)", 'E'),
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
    /// <summary>ED-37: false for a Line (an arrow without the head); move, resize, hit test as the arrow.</summary>
    public bool Head { get; init; } = true;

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

    private bool IsBox => Kind is MarkKind.Box or MarkKind.Ellipse or MarkKind.Highlight or MarkKind.Pixelate or MarkKind.Blur;
    private bool IsBadgeOrText => Kind is MarkKind.Text or MarkKind.Number or MarkKind.Stamp;

    /// <summary>Selection outline: the bounds; text, numbers and stamps with 4 px room around them.</summary>
    public Rect Frame
    {
        get
        {
            var b = Bounds;
            if (IsBadgeOrText) b.Inflate(4, 4);
            return b;
        }
    }

    /// <summary>
    /// Resize handles (ED-36): arrow start and tip; corners and edge middles of boxes, ellipses, highlights,
    /// pixelate and blur areas; the frame's corners of text, numbers and stamps (those scale as a whole).
    /// </summary>
    public Point[] Handles
    {
        get
        {
            if (Kind == MarkKind.Arrow) return new[] { A, B };
            var f = Frame;
            return (IsBox ? Core.Handles.Box : Core.Handles.Corners).Select(h => new Point(f.X + h.U * f.Width, f.Y + h.V * f.Height)).ToArray();
        }
    }

    /// <summary>Handle `h` is a box corner / edge middle given as (u, v) fractions of the frame; arrow ends: null.</summary>
    public (double U, double V)? HandleFraction(int h) =>
        Kind == MarkKind.Arrow ? null : (IsBox ? Core.Handles.Box : Core.Handles.Corners)[h];

    /// <summary>
    /// This mark (as it was when the drag began) with handle `h` dragged to `p`: arrow end moves; box edges follow
    /// (flip past the opposite edge); text, numbers and stamps scale around their centre (Core.Handles limits).
    /// </summary>
    public Mark Resized(int h, Point p)
    {
        if (Kind == MarkKind.Arrow) return h == 0 ? this with { A = p } : this with { B = p };
        if (IsBox)
        {
            var (x, y, w, hh) = Core.Handles.ResizeBox(R.X, R.Y, R.Width, R.Height, h, p.X, p.Y);
            return this with { R = new Rect(x, y, w, hh) };
        }
        var f = Frame;
        var c = new Point(f.X + f.Width / 2, f.Y + f.Height / 2);
        var from = Handles[h];
        var s = Core.Handles.Scale(Scale, c.X, c.Y, from.X, from.Y, p.X, p.Y);
        var k = s / Scale;
        // Badges are centred on A; text keeps its centre, so its top-left A moves with the scale.
        return this with { Scale = s, A = Kind == MarkKind.Text ? new Point(c.X + (A.X - c.X) * k, c.Y + (A.Y - c.Y) * k) : A };
    }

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
                var pen = new Pen(brush, m.LineWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                if (!m.Head) { dc.DrawLine(pen, m.A, m.B); break; } // Line: round caps, full length
                var v = m.B - m.A;
                var angle = Math.Atan2(v.Y, v.X);
                var head = Math.Max(12, m.Width * 4) * m.Scale;
                var shaftEnd = new Point(m.B.X - Math.Cos(angle) * head * 0.8, m.B.Y - Math.Sin(angle) * head * 0.8);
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

/// <summary>Pixelate / blur copies of the whole shot (ED-19, ED-20), at its pixel size; pixel math in Core.Redaction.</summary>
internal static class Filters
{
    public static System.Windows.Media.Imaging.BitmapSource Pixelate(System.Windows.Media.Imaging.BitmapSource img)
    {
        var px = Images.Bgra(img);
        Core.Redaction.Pixelate(px, img.PixelWidth, img.PixelHeight, Random.Shared);
        return Images.FromBgra(px, img.PixelWidth, img.PixelHeight, img.DpiX, img.DpiY);
    }

    public static System.Windows.Media.Imaging.BitmapSource Blur(System.Windows.Media.Imaging.BitmapSource img)
    {
        var px = Images.Bgra(img);
        Core.Redaction.Blur(px, img.PixelWidth, img.PixelHeight, Core.Redaction.BlurSigma(img.PixelWidth));
        return Images.FromBgra(px, img.PixelWidth, img.PixelHeight, img.DpiX, img.DpiY);
    }
}
