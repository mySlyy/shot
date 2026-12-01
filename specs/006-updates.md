# 006 Updates and releases

Mac: `mac/Sources/SlyyShot/Updater.swift`, `mac/scripts/build.sh`, `.github/workflows/slyy-shot.yml`,
`shot-install.sh`.

## Feed

| Id | Requirement | Mac | Win |
|---|---|---|---|
| UPD-01 | Feed: `https://api.github.com/repos/mySlyy/shot/releases?per_page=100`; newest non-draft, non-prerelease release with the platform's tag prefix and a valid X.Y.Z version. Mac `slyy-shot-v`, Win `slyy-shot-win-v`. | yes | impl |
| UPD-02 | Automatic: 10 s after launch, then every 6 h, if Check for Updates Automatically is on; silent unless a newer version exists and is not skipped. | yes | impl |
| UPD-03 | Manual (Check for Updates…): also offers a skipped version and reports "Slyy Shot is up to date" / "Update check failed". No write access to the install folder: "Cannot update in place" with the manual install command. | yes | impl |
| UPD-04 | Offer: "Slyy Shot X.Y.Z is available", "You have A.B.C." + first 800 chars of the release notes; "Install and Relaunch" / "Later" / "Skip This Version". | yes | impl |

## Verification (all must pass, else nothing is installed)

| Id | Requirement | Mac | Win |
|---|---|---|---|
| UPD-05 | Download the package and SHA256SUMS over HTTPS; SHA-256 of the package must match. | yes | impl |
| UPD-06 | Package identity and version match the offer (Mac: bundle id ai.slyy.shot, CFBundleShortVersionString). | yes | impl |
| UPD-07 | Signature valid AND by the pinned signer (Mac: `mac/Resources/update_signer.req`, Developer ID team W5FXZ96W6V; Win: Authenticode via WinVerifyTrust, publisher pinned to our certificate subject). No override. | yes | impl |
| UPD-08 | Swap in place, relaunch; roll back on failure; leftovers cleaned on next launch. | yes | impl |

Man-in-the-middle: TLS alone = medium risk (inspection proxies, rogue roots); SHA256SUMS comes over
the same channel, so integrity only. Authenticity comes from UPD-07. Residual risk: theft of the
signing identity (protect with MFA, GitHub environment for releases). Rotating a signing
certificate: add the new signer to the pin, release with the old one first.

## Releases

| Id | Requirement | Mac | Win |
|---|---|---|---|
| REL-01 | Release by pushing a tag on main: CI builds, signs, (Mac: notarizes), publishes package + SHA256SUMS. Never marked "Latest". Notes from the version's CHANGELOG section. | yes | impl |
| REL-02 | Rolling release with a stable download link: Mac `slyy-shot-latest/SlyyShot.dmg`; Win `slyy-shot-win-latest/SlyyShot-Setup.exe`. | yes | impl |
| REL-03 | CI refuses to publish unsigned or ad-hoc builds. Win: unsigned builds only as prerelease (never offered by the updater). | yes | impl |
| REL-04 | Install without admin rights (Mac: drag to Applications or `shot-install.sh`; Win: per-user installer into %LOCALAPPDATA%). | yes | impl |
| REL-06 | Win installer: light side image (paper) with the mark and name, small image = the app icon, 100 % and 200 % (`win/scripts/make_assets.py`). No version in the image. | n/a | impl |
| REL-05 | Win: framework-dependent app (about 2 MB, no bundled .NET). The installer installs the .NET 10 Desktop Runtime only when missing: version pinned and verified in CI (Microsoft SHA-512 + Authenticode), SHA-256 baked into the installer, any other download refused. This one step is machine-wide and asks for elevation (exception to REL-04). | - | impl |
