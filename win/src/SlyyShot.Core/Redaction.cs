using System;

namespace SlyyShot.Core;

/// <summary>
/// Pixelate and blur on BGRA32 pixel buffers (spec ED-19, ED-20), platform-neutral so they are tested on any OS.
/// Alpha is set to 255 (the shot is opaque). Same algorithms as the Mac app (Editor.swift pixelate / blur).
/// </summary>
public static class Redaction
{
    /// <summary>Pixelate block size: max(8, width / 100) px.</summary>
    public static int BlockSize(int width) => Math.Max(8, width / 100);

    /// <summary>Brightness jitter added to every block (all channels alike): uniform in [-Jitter, +Jitter].</summary>
    public const int Jitter = 12;

    /// <summary>
    /// Pixelate, hardened against depixelation: blurred first (σ = block size, so a block mixes in its neighbours),
    /// then each block gets its average plus a random ±12/255 brightness jitter. The original block averages,
    /// which depixelation tools match against rendered text, are not in the output.
    /// </summary>
    public static void Pixelate(byte[] bgra, int w, int h, Random rng)
    {
        var block = BlockSize(w);
        Blur(bgra, w, h, block);
        for (var by = 0; by < h; by += block)
        for (var bx = 0; bx < w; bx += block)
        {
            int ex = Math.Min(bx + block, w), ey = Math.Min(by + block, h);
            long b = 0, g = 0, r = 0;
            for (var y = by; y < ey; y++)
            for (var x = bx; x < ex; x++)
            {
                var i = (y * w + x) * 4;
                b += bgra[i]; g += bgra[i + 1]; r += bgra[i + 2];
            }
            long n = (ex - bx) * (ey - by);
            var j = rng.Next(-Jitter, Jitter + 1); // one brightness jitter per block: no colour speckle
            byte J(long sum) => (byte)Math.Clamp(sum / n + j, 0, 255);
            byte jb = J(b), jg = J(g), jr = J(r);
            for (var y = by; y < ey; y++)
            for (var x = bx; x < ex; x++)
            {
                var i = (y * w + x) * 4;
                bgra[i] = jb; bgra[i + 1] = jg; bgra[i + 2] = jr; bgra[i + 3] = 255;
            }
        }
    }

    /// <summary>Blur tool strength: σ = max(12, width / 100) px, text underneath is unreadable.</summary>
    public static double BlurSigma(int width) => Math.Max(12, width / 100.0);

    /// <summary>Gaussian blur (σ px) as three box blurs, edges clamped, in place.</summary>
    public static void Blur(byte[] bgra, int w, int h, double sigma)
    {
        var tmp = new byte[bgra.Length];
        foreach (var box in Boxes(sigma, 3))
        {
            var r = (box - 1) / 2;
            BoxH(bgra, tmp, w, h, r);
            BoxV(tmp, bgra, w, h, r);
        }
        for (var i = 3; i < bgra.Length; i += 4) bgra[i] = 255;
    }

    /// <summary>Box sizes whose repeated application approximates a Gaussian of `sigma`.</summary>
    private static int[] Boxes(double sigma, int n)
    {
        var wl = (int)Math.Floor(Math.Sqrt(12 * sigma * sigma / n + 1));
        if (wl % 2 == 0) wl--;
        var wu = wl + 2;
        var m = (int)Math.Round((12 * sigma * sigma - n * wl * wl - 4 * n * wl - 3 * n) / (-4.0 * wl - 4));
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
