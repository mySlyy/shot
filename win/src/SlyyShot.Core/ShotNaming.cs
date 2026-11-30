using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace SlyyShot.Core;

/// <summary>
/// Shot file names (spec CAP-05): slyy-NNNNN.png, 5 digits zero-padded, never reused.
/// Next number = max(highest number in the folder, stored lastShotNumber) + 1, skipping existing names.
/// </summary>
public static class ShotNaming
{
    public static string FileName(int n) => "slyy-" + n.ToString("D5", CultureInfo.InvariantCulture) + ".png";

    /// <summary>Number of a slyy-NNNNN.png name (any digit count, ASCII digits only), else null.</summary>
    public static int? NumberOf(string name)
    {
        if (!name.StartsWith("slyy-", StringComparison.Ordinal) || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;
        var digits = name.Substring(5, name.Length - 9);
        if (digits.Length == 0 || !digits.All(c => c >= '0' && c <= '9')) return null;
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    /// <summary>Next free number given the folder's file names, the stored highest number and an existence check.</summary>
    public static int Next(IEnumerable<string> namesInFolder, int lastShotNumber, Func<string, bool> exists)
    {
        var highest = namesInFolder.Select(NumberOf).Where(n => n.HasValue).Select(n => n!.Value).DefaultIfEmpty(0).Max();
        var n = Math.Max(highest, lastShotNumber) + 1;
        while (exists(FileName(n))) n++;
        return n;
    }

    /// <summary>Next shot path in `folder` (folder must exist).</summary>
    public static (string Path, int Number) NextIn(string folder, int lastShotNumber)
    {
        var names = Directory.EnumerateFiles(folder).Select(System.IO.Path.GetFileName).OfType<string>();
        var n = Next(names, lastShotNumber, name => File.Exists(System.IO.Path.Combine(folder, name)));
        return (System.IO.Path.Combine(folder, FileName(n)), n);
    }
}
