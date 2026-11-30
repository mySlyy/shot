using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Windows;
using SlyyShot.Core;

namespace SlyyShot;

/// <summary>
/// Self-update (spec 006): newest slyy-shot-win-v* release -> download installer + SHA256SUMS -> SHA-256,
/// Authenticode valid AND signed by the pinned publisher -> run the installer silently, exit.
/// Fail closed: any check failing installs nothing, with no override.
/// </summary>
internal sealed class Updater
{
    /// <summary>
    /// UPD-07 pinned signer: subject O and CN of the code-signing certificate (Azure Trusted Signing, identity
    /// validation of Wapsol GmbH) and the issuer organisation. Rotating identity: add the new one here and release
    /// that with the old certificate first, else installed copies refuse the update.
    /// </summary>
    internal static readonly (string SubjectOrg, string IssuerOrg)[] PinnedSigners = { ("Wapsol GmbH", "Microsoft Corporation") };

    private static readonly HttpClient Http = CreateClient();
    private bool checking;

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"SlyyShot/{CurrentVersion}"); // GitHub requires a User-Agent; no personal data
        return c;
    }

    public static AppVersion CurrentVersion =>
        AppVersion.Parse(typeof(Updater).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "") ?? new AppVersion(0, 0, 0);

    private static string Arch => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";

    /// <summary>UPD-02 (automatic, silent unless something new) / UPD-03 (manual, reports everything).</summary>
    public async void Check(bool userInitiated)
    {
        if (checking) return;
        checking = true;
        try
        {
            List<GitHubRelease>? releases;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, ReleaseFeed.ApiUrl);
                req.Headers.Accept.ParseAdd("application/vnd.github+json"); // API only; downloads take any type
                using var res = await Http.SendAsync(req);
                res.EnsureSuccessStatusCode();
                releases = await res.Content.ReadFromJsonAsync<List<GitHubRelease>>();
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                if (userInitiated) Alert.Info("Update check failed", e.Message);
                return;
            }
            var newest = ReleaseFeed.Newest(releases ?? new List<GitHubRelease>());
            var current = CurrentVersion;
            if (newest is not { } n || !(n.Version > current))
            {
                if (userInitiated) Alert.Info("Slyy Shot is up to date", $"Version {current} is the newest.");
                return;
            }
            if (!userInitiated && Settings.Data.SkippedVersion == n.Version.ToString()) return;
            var notes = (n.Release.Body ?? "").Trim();
            if (notes.Length > 800) notes = notes[..800];
            var choice = Alert.Show($"Slyy Shot {n.Version} is available", $"You have {current}." + (notes.Length > 0 ? "\n\n" + notes : ""),
                new[] { "Install and Relaunch", "Later", "Skip This Version" }, lastIsCancel: false); // UPD-04
            if (choice == 0) await Install(n.Release, n.Version);
            else if (choice == 2) Settings.Change(s => s.SkippedVersion = n.Version.ToString());
        }
        finally { checking = false; }
    }

    private static async Task Install(GitHubRelease release, AppVersion version)
    {
        var name = ReleaseFeed.InstallerName(version, Arch);
        var installer = release.Assets.FirstOrDefault(a => a.Name == name);
        var sums = release.Assets.FirstOrDefault(a => a.Name == "SHA256SUMS");
        if (installer is null || sums is null)
        {
            Alert.Info("Update failed", $"Release {release.TagName} has no {name} or SHA256SUMS.");
            return;
        }
        string file;
        try { file = await DownloadAndVerify(installer.Url, sums.Url, name); }
        catch (Exception e) when (e is UpdateException or HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or CryptographicException)
        {
            Alert.Info("Update failed", e.Message);
            return;
        }
        try
        {
            // UPD-08: silent per-user install; the installer closes this app, replaces it and starts the new one.
            Process.Start(new ProcessStartInfo(file, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = false });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
        {
            Alert.Info("Update failed", e.Message);
            return;
        }
        Application.Current.Shutdown();
    }

    /// <summary>UPD-05..07. Returns the verified installer path.</summary>
    internal static async Task<string> DownloadAndVerify(string url, string sumsUrl, string name)
    {
        if (!url.StartsWith("https://", StringComparison.Ordinal) || !sumsUrl.StartsWith("https://", StringComparison.Ordinal))
            throw new UpdateException("Download is not HTTPS; nothing installed.");
        var dir = Path.Combine(Path.GetTempPath(), "SlyyShot-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, name);
        var sumsText = await Http.GetStringAsync(sumsUrl);
        var expected = Sha256Sums.Find(sumsText, name) ?? throw new UpdateException($"SHA256SUMS has no entry for {name}; nothing installed.");
        await using (var src = await Http.GetStreamAsync(url))
        await using (var dst = File.Create(file))
            await src.CopyToAsync(dst);
        string actual;
        await using (var fs = File.OpenRead(file)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(fs));
        if (actual != expected) throw new UpdateException("Checksum mismatch; nothing installed.");
        // SHA256SUMS comes from the same release: integrity only. Authenticity is the pinned signature.
        VerifySignature(file);
        return file;
    }

    /// <summary>UPD-07: valid Authenticode signature (chain + revocation) by a pinned publisher.</summary>
    internal static void VerifySignature(string file)
    {
        var status = WinTrust.Verify(file);
        if (status != 0) throw new UpdateException($"The download's signature is not valid (0x{status:X8}); nothing installed.");
        X509Certificate2 cert;
#pragma warning disable SYSLIB0057 // signer of a signed file: CreateFromSignedFile is the API for that
        try { cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)); }
#pragma warning restore SYSLIB0057
        catch (CryptographicException) { throw new UpdateException("The download is not signed; nothing installed."); }
        var subjectOrg = Rdn(cert.SubjectName, "O");
        var issuerOrg = Rdn(cert.IssuerName, "O");
        if (!PinnedSigners.Any(p => p.SubjectOrg == subjectOrg && p.IssuerOrg == issuerOrg))
            throw new UpdateException($"The download is signed by \"{subjectOrg}\", not by Slyy Shot's publisher; nothing installed.");
    }

    /// <summary>First value of an RDN (e.g. "O") in a distinguished name.</summary>
    internal static string? Rdn(X500DistinguishedName dn, string key)
    {
        foreach (var part in dn.Decode(X500DistinguishedNameFlags.UseNewLines).Split('\n'))
        {
            var p = part.Trim();
            if (p.StartsWith(key + "=", StringComparison.Ordinal)) return p[(key.Length + 1)..].Trim('"');
        }
        return null;
    }

    /// <summary>Leftover update downloads (UPD-08): removed on the next start.</summary>
    public static void CleanUp()
    {
        try
        {
            foreach (var d in Directory.EnumerateDirectories(Path.GetTempPath(), "SlyyShot-update-*"))
                try { Directory.Delete(d, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        catch (IOException) { }
    }
}

internal sealed class UpdateException(string message) : Exception(message);

/// <summary>WinVerifyTrust (WINTRUST_ACTION_GENERIC_VERIFY_V2): signature, chain to a trusted root, revocation of the whole chain.</summary>
internal static class WinTrust
{
    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData, pSIPClientData;
        public uint dwUIChoice, fdwRevocationChecks, dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData, pwszURLReference;
        public uint dwProvFlags, dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid action, ref WINTRUST_DATA data);

    private const uint WTD_UI_NONE = 2, WTD_REVOKE_WHOLECHAIN = 1, WTD_CHOICE_FILE = 1, WTD_STATEACTION_VERIFY = 1, WTD_STATEACTION_CLOSE = 2;
    private const uint WTD_REVOCATION_CHECK_CHAIN = 0x40;

    /// <summary>0 = trusted; else the HRESULT.</summary>
    public static int Verify(string path)
    {
        var fileInfo = new WINTRUST_FILE_INFO { cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(), pcwszFilePath = path };
        var pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(fileInfo, pFile, false);
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_WHOLECHAIN,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = pFile,
                dwStateAction = WTD_STATEACTION_VERIFY,
                dwProvFlags = WTD_REVOCATION_CHECK_CHAIN,
            };
            var result = WinVerifyTrust(IntPtr.Zero, GenericVerifyV2, ref data);
            data.dwStateAction = WTD_STATEACTION_CLOSE;
            WinVerifyTrust(IntPtr.Zero, GenericVerifyV2, ref data);
            return result;
        }
        finally
        {
            Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile);
            Marshal.FreeHGlobal(pFile);
        }
    }
}
