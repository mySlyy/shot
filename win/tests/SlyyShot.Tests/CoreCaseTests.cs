using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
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

    private static double[] Nums(JsonNode? n) => n!.AsArray().Select(x => x!.GetValue<double>()).ToArray();

    [Theory, MemberData(nameof(Rows), "resize_box")]
    public void ResizeBox(string id, string json)
    {
        var r = Row(json);
        var b = Nums(r["box"]); var to = Nums(r["to"]); var e = Nums(r["expect"]);
        var got = Handles.ResizeBox(b[0], b[1], b[2], b[3], r["handle"]!.GetValue<int>(), to[0], to[1]);
        Assert.True(new[] { got.X, got.Y, got.W, got.H }.SequenceEqual(e), $"{id}: got {got}");
    }

    [Theory, MemberData(nameof(Rows), "scale_handle")]
    public void ScaleHandle(string id, string json)
    {
        var r = Row(json);
        var c = Nums(r["center"]); var f = Nums(r["from"]); var t = Nums(r["to"]);
        var got = Handles.Scale(r["scale"]!.GetValue<double>(), c[0], c[1], f[0], f[1], t[0], t[1]);
        Assert.True(Math.Abs(r["expect"]!.GetValue<double>() - got) < 1e-9, $"{id}: got {got}");
    }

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

/// <summary>T-CORE-1xx: update signer pin (UPD-07).</summary>
public class SignerPinTests
{
    private static X500DistinguishedName Dn(string s) => new(s);
    private const string Issuer = "CN=Microsoft ID Verified CS EOC CA 01, O=Microsoft Corporation, C=US";

    [Theory]
    [InlineData("T-CORE-100", "CN=Wapsol GmbH, O=Wapsol GmbH, L=Hamburg, C=DE", Issuer, true)]
    [InlineData("T-CORE-101", "CN=Wapsol GmbH, O=Wapsol GmbH, C=US", Issuer, false)]                 // other country
    [InlineData("T-CORE-102", "CN=Evil, O=Wapsol GmbH, C=DE", Issuer, false)]                        // other CN
    [InlineData("T-CORE-103", "CN=Wapsol GmbH, O=Wapsol GmbH Ltd, C=DE", Issuer, false)]             // other O
    [InlineData("T-CORE-104", "CN=Wapsol GmbH, O=Wapsol GmbH, C=DE", "CN=Some CA, O=Microsoft Corporation, C=US", false)] // other issuing CA
    [InlineData("T-CORE-105", "CN=Wapsol GmbH, O=Wapsol GmbH, C=DE", "CN=Microsoft ID Verified CS EOC CA 02, O=Evil Corp, C=US", false)]
    [InlineData("T-CORE-106", "CN=Wapsol GmbH, O=Wapsol GmbH, O=Other, C=DE", Issuer, false)]        // duplicated O
    public void Pin(string id, string subject, string issuer, bool expect) =>
        Assert.True(expect == SignerPin.IsPinned(Dn(subject), Dn(issuer)), id);
}

/// <summary>T-CORE-11x: redaction (ED-19, ED-20).</summary>
public class RedactionTests
{
    private const int W = 64, H = 32; // block 8 px

    /// <summary>Black background with white "text" strokes in the left half.</summary>
    private static byte[] Sample()
    {
        var px = new byte[W * H * 4];
        for (var i = 3; i < px.Length; i += 4) px[i] = 255;
        for (var y = 10; y < 22; y++)
        for (var x = 4; x < 30; x += 3)
        {
            var i = (y * W + x) * 4;
            px[i] = px[i + 1] = px[i + 2] = 255;
        }
        return px;
    }

    private static byte At(byte[] px, int x, int y, int c = 0) => px[(y * W + x) * 4 + c];

    [Fact] // T-CORE-110: every block is one colour, opaque
    public void BlocksAreUniform()
    {
        var px = Sample();
        Redaction.Pixelate(px, W, H, new Random(1));
        for (var by = 0; by < H; by += 8)
        for (var bx = 0; bx < W; bx += 8)
        for (var y = by; y < by + 8; y++)
        for (var x = bx; x < bx + 8; x++)
        {
            for (var c = 0; c < 3; c++) Assert.Equal(At(px, bx, by, c), At(px, x, y, c));
            Assert.Equal(255, At(px, x, y, 3));
        }
    }

    /// <summary>Random whose Next(min, max) is always the midpoint: zero jitter, isolates the blur.</summary>
    private sealed class ZeroJitter : Random
    {
        public override int Next(int minValue, int maxValue) => (minValue + maxValue - 1) / 2;
    }

    [Fact] // T-CORE-111: blurred first: content leaks into a neighbouring block whose plain average is black
    public void NeighbourBlocksMix()
    {
        var px = Sample();
        Redaction.Pixelate(px, W, H, new ZeroJitter());
        // Block (32..39, 8..15) holds no white pixel: plain pixelation leaves it 0, the blurred one does not.
        Assert.True(At(px, 32, 8) > 0, $"got {At(px, 32, 8)}");
    }

    [Fact] // T-CORE-112: jitter: the same input gives different blocks with different random streams
    public void JitterVariesOutput()
    {
        var a = Sample(); var b = Sample();
        Redaction.Pixelate(a, W, H, new Random(1));
        Redaction.Pixelate(b, W, H, new Random(2));
        Assert.NotEqual(a, b);
        for (var i = 0; i < a.Length; i++) Assert.True(Math.Abs(a[i] - b[i]) <= 2 * Redaction.Jitter);
    }

    [Fact] // T-CORE-113: blur keeps size and opacity, spreads a bright spot
    public void BlurSpreads()
    {
        var px = Sample();
        Redaction.Blur(px, W, H, 4);
        Assert.True(At(px, 2, 16) > 0);
        Assert.Equal(255, At(px, 0, 0, 3));
    }
}
