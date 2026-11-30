using System;
using System.IO;
using System.Linq;

namespace SlyyShot.Core;

/// <summary>Rename rules (spec ED-31).</summary>
public static class FileNames
{
    /// <summary>Characters Windows forbids in names become "-" (Mac: "/" and ":").</summary>
    private static readonly char[] Forbidden = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };

    /// <summary>
    /// New file name for a rename of `currentName` to the user's `input`: trimmed, forbidden characters
    /// replaced, the extension kept (a typed ".png" is not doubled). Null = nothing to do or invalid
    /// (empty, starts with "." or is a reserved device name).
    /// </summary>
    public static string? RenameTarget(string currentName, string input)
    {
        var ext = Path.GetExtension(currentName);
        var b = new string(input.Trim().Select(c => Forbidden.Contains(c) || char.IsControl(c) ? '-' : c).ToArray()).TrimEnd('.', ' ');
        if (ext.Length > 0 && b.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) b = b.Substring(0, b.Length - ext.Length).TrimEnd('.', ' ');
        if (b.Length == 0 || b.StartsWith('.')) return null;
        var stem = b.Split('.')[0].ToUpperInvariant();
        string[] reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                              "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
        if (reserved.Contains(stem)) return null;
        var target = b + ext;
        return target == currentName ? null : target;
    }

    /// <summary>Save As suggestion (ED-28): "&lt;name&gt;-edited.png".</summary>
    public static string EditedName(string currentName) => Path.GetFileNameWithoutExtension(currentName) + "-edited.png";
}
