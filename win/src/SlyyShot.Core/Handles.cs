using System;

namespace SlyyShot.Core;

/// <summary>
/// Resize handles of a selected mark (spec ED-36), OS-free so it is tested on any OS.
/// Boxes (box, ellipse, highlight, pixelate, blur): 8 handles, corners and edge middles; the dragged edges follow
/// the pointer, the opposite ones stay, a drag past the opposite edge flips the box. Text, numbers and stamps:
/// 4 corner handles that scale the mark around its centre. Arrows: their two ends (done in the apps).
/// Mac twin: Mark.resized(handle:to:) in mac/Sources/SlyyShot/Editor.swift (same rules and limits).
/// </summary>
public static class Handles
{
    /// <summary>Box handles as fractions (u, v) of the box, from the top-left corner clockwise.</summary>
    public static readonly (double U, double V)[] Box = { (0, 0), (0.5, 0), (1, 0), (1, 0.5), (1, 1), (0.5, 1), (0, 1), (0, 0.5) };
    /// <summary>Corner handles of text, numbers and stamps (they scale as a whole).</summary>
    public static readonly (double U, double V)[] Corners = { (0, 0), (1, 0), (1, 1), (0, 1) };

    /// <summary>Scale limits of a text / number / stamp mark (1 = as drawn with its width step).</summary>
    public const double MinScale = 0.25, MaxScale = 8;

    /// <summary>Box (x, y, w, h) with box handle `handle` dragged to (px, py); normalised (w, h >= 0).</summary>
    public static (double X, double Y, double W, double H) ResizeBox(double x, double y, double w, double h, int handle, double px, double py)
    {
        var (u, v) = Box[handle];
        double x0 = x, x1 = x + w, y0 = y, y1 = y + h;
        if (u == 0) x0 = px; else if (u == 1) x1 = px; // middle handles (u or v = 0.5) leave that axis alone
        if (v == 0) y0 = py; else if (v == 1) y1 = py;
        return (Math.Min(x0, x1), Math.Min(y0, y1), Math.Abs(x1 - x0), Math.Abs(y1 - y0));
    }

    /// <summary>
    /// New scale of a text / number / stamp mark whose corner handle, at (hx, hy) when the drag began, is now at
    /// (px, py): the scale grows with the handle's distance from the centre (cx, cy), clamped to MinScale..MaxScale.
    /// </summary>
    public static double Scale(double scale, double cx, double cy, double hx, double hy, double px, double py)
    {
        var d0 = Math.Sqrt((hx - cx) * (hx - cx) + (hy - cy) * (hy - cy));
        if (d0 < 1e-9) return scale;
        var d1 = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        return Math.Clamp(scale * d1 / d0, MinScale, MaxScale);
    }
}
