using System;
using System.Collections.Generic;

namespace SlyyShot.Core;

/// <summary>sRGB colour 0..255 per channel.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Hex(int v) => new((byte)(v >> 16), (byte)(v >> 8 & 0xFF), (byte)(v & 0xFF));
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>Editor colours (spec ED-22): Apple's 12 system colours, fixed light-mode sRGB, same as the Mac app.</summary>
public static class Palette
{
    public static readonly IReadOnlyList<(string Name, Rgb Color)> Colors = new[]
    {
        ("Red", Rgb.Hex(0xFF3B30)), ("Orange", Rgb.Hex(0xFF9500)), ("Yellow", Rgb.Hex(0xFFCC00)), ("Green", Rgb.Hex(0x34C759)),
        ("Mint", Rgb.Hex(0x00C7BE)), ("Teal", Rgb.Hex(0x30B0C7)), ("Cyan", Rgb.Hex(0x32ADE6)), ("Blue", Rgb.Hex(0x007AFF)),
        ("Indigo", Rgb.Hex(0x5856D6)), ("Purple", Rgb.Hex(0xAF52DE)), ("Pink", Rgb.Hex(0xFF2D55)), ("Brown", Rgb.Hex(0xA2845E)),
    };

    /// <summary>Accept ✓ badge (ED-17): #219640, 3.8:1 against white.</summary>
    public static readonly Rgb Accept = Rgb.Hex(0x219640);
    /// <summary>Refuse ✗ badge (ED-18): #E5372C, 4.3:1 against white.</summary>
    public static readonly Rgb Refuse = Rgb.Hex(0xE5372C);
}

/// <summary>
/// WCAG 2 relative luminance and contrast (spec ED-24), as the Mac app's Contrast.swift.
/// Per channel c in 0..1: linear = c &lt;= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055)^2.4;
/// L = 0.2126 R + 0.7152 G + 0.0722 B.
/// </summary>
public static class Contrast
{
    public const double LargeTextMinimum = 3;

    public static double Luminance(Rgb c)
    {
        static double Lin(byte v)
        {
            var x = v / 255.0;
            return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    public static double Ratio(double l1, double l2) => (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);

    /// <summary>True = white text. White wins when it reaches 3:1, else the higher contrast wins.</summary>
    public static bool WhiteTextOn(Rgb c)
    {
        var l = Luminance(c);
        var white = Ratio(l, 1);
        return white >= LargeTextMinimum || white >= Ratio(l, 0);
    }
}
