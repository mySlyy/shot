using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using SlyyShot.Core;
using Xunit;

namespace SlyyShot.Tests;

/// <summary>Table tests from tests/cases/core.json; each row carries its id (T-CORE-nnn) and spec id.</summary>
public class CoreCaseTests
{
    private static readonly JsonObject Cases =
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cases", "core.json")))!.AsObject();

    public static IEnumerable<object[]> Rows(string group) =>
        Cases[group]!.AsArray().Select(n => new object[] { n!["id"]!.GetValue<string>(), n.ToJsonString() });

    private static JsonObject Row(string json) => JsonNode.Parse(json)!.AsObject();
    private static string[] Strings(JsonNode? n) => n!.AsArray().Select(x => x!.GetValue<string>()).ToArray();

    [Theory, MemberData(nameof(Rows), "naming")]
    public void Naming(string id, string json)
    {
        var r = Row(json);
        var existing = Strings(r["existing"]).ToHashSet();
        var n = ShotNaming.Next(Strings(r["names"]), r["last"]!.GetValue<int>(), existing.Contains);
        Assert.True(r["expect"]!.GetValue<int>() == n, $"{id}: got {n}");
    }

    [Theory, MemberData(nameof(Rows), "file_name")]
    public void FileName(string id, string json)
    {
        var r = Row(json);
        Assert.True(r["expect"]!.GetValue<string>() == ShotNaming.FileName(r["n"]!.GetValue<int>()), id);
    }

    [Theory, MemberData(nameof(Rows), "versions")]
    public void Versions(string id, string json)
    {
        var r = Row(json);
        var a = AppVersion.Parse(r["a"]!.GetValue<string>())!;
        var b = AppVersion.Parse(r["b"]!.GetValue<string>())!;
        Assert.True(r["expect"]!.GetValue<int>() == Math.Sign(a.CompareTo(b)), id);
    }

    [Theory, MemberData(nameof(Rows), "invalid_versions")]
    public void InvalidVersions(string id, string json)
    {
        foreach (var v in Strings(Row(json)["values"])) Assert.True(AppVersion.Parse(v) is null, $"{id}: '{v}' parsed");
    }

    [Theory, MemberData(nameof(Rows), "feed")]
    public void Feed(string id, string json)
    {
        var r = Row(json);
        var releases = JsonSerializer.Deserialize<List<GitHubRelease>>(r["releases"]!.ToJsonString())!;
        var newest = ReleaseFeed.Newest(releases);
        var expect = r["expect"]?.GetValue<string>();
        Assert.True(expect == newest?.Version.ToString(), $"{id}: got {newest?.Version}");
    }

    [Theory, MemberData(nameof(Rows), "sha256sums")]
    public void Sums(string id, string json)
    {
        var r = Row(json);
        var got = Sha256Sums.Find(r["sums"]!.GetValue<string>(), r["file"]!.GetValue<string>());
        Assert.True(r["expect"]?.GetValue<string>() == got, $"{id}: got {got}");
    }

    [Theory, MemberData(nameof(Rows), "contrast")]
    public void ContrastRule(string id, string json)
    {
        var r = Row(json);
        var c = Rgb.Hex(Convert.ToInt32(r["hex"]!.GetValue<string>(), 16));
        Assert.True(r["white"]!.GetValue<bool>() == Contrast.WhiteTextOn(c), id);
    }

    [Theory, MemberData(nameof(Rows), "shortcut_display")]
    public void ShortcutDisplay(string id, string json)
    {
        var r = Row(json);
        var s = new Shortcut(r["vk"]!.GetValue<int>(), (Mods)r["mods"]!.GetValue<int>());
        Assert.True(r["expect"]!.GetValue<string>() == s.Display, $"{id}: got {s.Display}");
    }

    [Theory, MemberData(nameof(Rows), "shortcut_valid")]
    public void ShortcutValid(string id, string json)
    {
        var r = Row(json);
        var s = new Shortcut(r["vk"]!.GetValue<int>(), (Mods)r["mods"]!.GetValue<int>());
        Assert.True(r["expect"]!.GetValue<bool>() == s.IsValid, id);
    }

    [Theory, MemberData(nameof(Rows), "rename")]
    public void Rename(string id, string json)
    {
        var r = Row(json);
        var got = FileNames.RenameTarget(r["current"]!.GetValue<string>(), r["input"]!.GetValue<string>());
        Assert.True(r["expect"]?.GetValue<string>() == got, $"{id}: got {got}");
    }
}

/// <summary>Non-table checks.</summary>
public class CoreTests
{
    [Fact] // T-CORE-090 SC-12
    public void ConflictFindsOtherActionAndEditLast()
    {
        var map = new Dictionary<ShortcutAction, Shortcut?> { [ShortcutAction.Window] = new('5', Mods.Ctrl | Mods.Shift) };
        Shortcut? Current(ShortcutAction a) => map.TryGetValue(a, out var s) ? s : ShortcutDefaults.Default(a);
        Assert.Equal("Capture Window", ShortcutDefaults.Conflict(new('5', Mods.Ctrl | Mods.Shift), ShortcutAction.Area, Current));
        Assert.Equal("Edit Last Shot", ShortcutDefaults.Conflict(new('E', Mods.Ctrl | Mods.Shift), ShortcutAction.Area, Current));
        Assert.Null(ShortcutDefaults.Conflict(new('9', Mods.Ctrl | Mods.Alt), ShortcutAction.Area, Current));
    }

    [Fact] // T-CORE-091 SC-07
    public void SettingsRoundTripKeepsRemovedShortcutAsNull()
    {
        var path = Path.Combine(Path.GetTempPath(), "slyy-shot-test-" + Guid.NewGuid() + ".json");
        try
        {
            var s = new SettingsData { LastShotNumber = 12 };
            s.Shortcuts[nameof(ShortcutAction.Screen)] = null;
            s.Shortcuts[nameof(ShortcutAction.Area)] = new('A', Mods.Ctrl | Mods.Alt);
            s.Save(path);
            var t = SettingsData.Load(path);
            Assert.Equal(12, t.LastShotNumber);
            Assert.Null(t.ShortcutFor(ShortcutAction.Screen));
            Assert.Equal(new Shortcut('A', Mods.Ctrl | Mods.Alt), t.ShortcutFor(ShortcutAction.Area));
            Assert.Equal(ShortcutDefaults.Default(ShortcutAction.Window), t.ShortcutFor(ShortcutAction.Window));
            Assert.True(t.CopyToClipboard && t.PlaySound && t.AutoUpdate && !t.OpenEditor);
        }
        finally { File.Delete(path); }
    }

    [Fact] // T-CORE-092 ED-22
    public void PaletteIsTheMacPalette()
    {
        Assert.Equal(12, Palette.Colors.Count);
        Assert.Equal("#FF3B30", Palette.Colors[0].Color.ToString());
        Assert.Equal("#A2845E", Palette.Colors[11].Color.ToString());
    }

    [Fact] // T-CORE-093 UPD-01
    public void InstallerNamePerArch() =>
        Assert.Equal("SlyyShot-Setup-0.1.0-arm64.exe", ReleaseFeed.InstallerName(new AppVersion(0, 1, 0), "arm64"));
}
