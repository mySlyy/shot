# Slyy Shot for Windows

Tray app with the same behaviour as the Mac app (`../specs/`, Win column). C# / .NET 10, WPF
(+ WinForms for the tray icon). Windows 10 2004+ / 11, x64 and arm64, per-user install, no admin.

| Folder | What |
|---|---|
| `src/SlyyShot.Core/` | platform-neutral logic: shot naming, versions, release feed, SHA256SUMS, shortcuts model, palette, WCAG contrast, settings |
| `src/SlyyShot/` | the app: tray + menu (`AppController`), hotkeys, capture (`Capture/`), thumbnail, editor (`Editor/`), updater |
| `tests/` | xUnit tests of Core, driven by `tests/cases/core.json` (T-CORE-nnn, spec ids) |
| `installer/slyyshot.iss` | Inno Setup per-user installer; installs the .NET 10 Desktop Runtime when missing (REL-05) |
| `scripts/make_assets.py` | regenerates `src/SlyyShot/Assets/` (sounds, icon) |

## Build and test

Any OS with the .NET 10 SDK (the app compiles on macOS / Linux too, it only runs on Windows):

    dotnet test win/tests/SlyyShot.Tests
    dotnet build win/src/SlyyShot

On Windows, run it: `dotnet run --project win/src/SlyyShot`. Settings: `%APPDATA%\SlyyShot\settings.json`,
log: `%APPDATA%\SlyyShot\log.txt`, shots: `Pictures\Slyy Shot`.

## Release

CI only (`.github/workflows/slyy-shot-win.yml`): add the version's section to `win/CHANGELOG.md`, then push
tag `slyy-shot-win-v<version>` on main. Pull requests touching `win/` build and test, installers are run
artifacts. Downloads: `https://github.com/mySlyy/shot/releases/download/slyy-shot-win-latest/SlyyShot-Setup.exe`
(x64) and `SlyyShot-Setup-arm64.exe`.

## .NET runtime (REL-05)

`SlyyShot.exe` is framework-dependent (about 2 MB; self-contained was 65-70 MB). It needs the .NET 10
Desktop Runtime of its architecture. CI step "Pin .NET 10 Desktop Runtime" takes the newest 10.0 patch from
Microsoft's release metadata, checks SHA-512 and the Microsoft Authenticode signature, and passes URL +
SHA-256 to ISCC (`/DDotnetUrl /DDotnetSha256 /DDotnetVersion`, required, the build fails without). Setup
looks for `Program Files\dotnet[\x64]\shared\Microsoft.WindowsDesktop.App\10.*`; if missing it downloads
the pinned file, refuses a hash mismatch and runs it (`/install /quiet /norestart`, one UAC prompt,
machine-wide). Users without admin rights install the runtime via IT. Newer 10.0 patches come from
Windows Update / Microsoft, not from us.

## Signing (open)

Azure Trusted Signing (Wapsol GmbH identity validation), about 9 € / month. Set repo secrets
`AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`, `TS_ENDPOINT`, `TS_ACCOUNT`, `TS_PROFILE`
yourself (`! gh secret set NAME -R mySlyy/shot`). Until then releases are unsigned prereleases:
SmartScreen warns, the updater offers nothing.

The updater pins the signer in `SignerPin.Pinned (Core)` (subject CN and O = Wapsol GmbH, C = DE; issuer
O = Microsoft Corporation, CN = Microsoft ID Verified CS …); CI checks every signed file against it. Change the pin only by adding the new
signer, releasing that with the old one first (same rule as the Mac app).

## Man-in-the-middle risk

| Path | Risk | Mitigation |
|---|---|---|
| Update feed (GitHub API, HTTPS) | medium: TLS interception (corporate proxy, rogue root) could fake "a new version exists" | harmless alone: nothing installs without the checks below |
| Installer download (HTTPS) | medium: a swapped installer | SHA-256 from SHA256SUMS (integrity only, same channel) + Authenticode valid with revocation check + pinned publisher (authenticity); fail closed, no override |
| First download from the website | medium until signed: an unsigned installer cannot be told apart from a fake | sign releases (Trusted Signing); users check SHA256SUMS on the release page |
| .NET runtime download by setup (HTTPS) | low: a swapped runtime installer would run elevated | SHA-256 pinned at build time from a file CI verified (Microsoft SHA-512 + Authenticode); mismatch = setup stops |
| Residual | low: theft of the signing identity | MFA on Azure / GitHub, secrets only in the release workflow |
