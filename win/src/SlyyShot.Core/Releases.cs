using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace SlyyShot.Core;

/// <summary>App version X.Y.Z (spec UPD-01): exactly three non-negative integers.</summary>
public sealed record AppVersion(int Major, int Minor, int Patch) : IComparable<AppVersion>
{
    public static AppVersion? Parse(string s)
    {
        var parts = s.Split('.');
        if (parts.Length != 3) return null;
        var n = new int[3];
        for (var i = 0; i < 3; i++)
        {
            if (parts[i].Length == 0 || !parts[i].All(c => c >= '0' && c <= '9')) return null;
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return null;
        }
        return new AppVersion(n[0], n[1], n[2]);
    }

    public int CompareTo(AppVersion? other)
    {
        if (other is null) return 1;
        var c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        return c != 0 ? c : Patch.CompareTo(other.Patch);
    }

    public static bool operator <(AppVersion a, AppVersion b) => a.CompareTo(b) < 0;
    public static bool operator >(AppVersion a, AppVersion b) => a.CompareTo(b) > 0;
    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}

/// <summary>GitHub release as returned by the releases API (fields we use).</summary>
public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")] public string TagName { get; set; } = "";
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
    [JsonPropertyName("body")] public string? Body { get; set; }
    [JsonPropertyName("assets")] public List<GitHubAsset> Assets { get; set; } = new();
}

public sealed class GitHubAsset
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")] public string Url { get; set; } = "";
}

public static class ReleaseFeed
{
    /// <summary>Windows tags (spec UPD-01); the Mac app uses slyy-shot-v and never sees these.</summary>
    public const string TagPrefix = "slyy-shot-win-v";
    public const string ApiUrl = "https://api.github.com/repos/mySlyy/shot/releases?per_page=100";

    /// <summary>Newest non-draft, non-prerelease release with our tag prefix and a valid version.</summary>
    public static (GitHubRelease Release, AppVersion Version)? Newest(IEnumerable<GitHubRelease> releases) =>
        releases
            .Where(r => !r.Draft && !r.Prerelease && r.TagName.StartsWith(TagPrefix, StringComparison.Ordinal))
            .Select(r => (Release: r, Version: AppVersion.Parse(r.TagName.Substring(TagPrefix.Length))))
            .Where(x => x.Version is not null)
            .Select(x => (x.Release, Version: x.Version!))
            .OrderByDescending(x => x.Version)
            .Cast<(GitHubRelease, AppVersion)?>()
            .FirstOrDefault();

    /// <summary>Installer asset name per architecture (built by .github/workflows/slyy-shot-win.yml).</summary>
    public static string InstallerName(AppVersion v, string arch) => $"SlyyShot-Setup-{v}-{arch}.exe";
}

/// <summary>SHA256SUMS lines: "&lt;64 hex&gt;  &lt;file name&gt;" (shasum / sha256sum format, optional '*' binary marker).</summary>
public static class Sha256Sums
{
    public static string? Find(string sums, string fileName)
    {
        foreach (var raw in sums.Split('\n'))
        {
            var line = raw.Trim();
            var space = line.IndexOf(' ');
            if (space != 64) continue;
            var hash = line.Substring(0, 64);
            var name = line.Substring(64).TrimStart(' ').TrimStart('*');
            if (name == fileName && hash.All(Uri.IsHexDigit)) return hash.ToLowerInvariant();
        }
        return null;
    }
}
