; Slyy Shot for Windows: per-user installer (spec REL-04), no admin rights.
; Built by .github/workflows/slyy-shot-win.yml:
;   ISCC /DAppVersion=0.1.0 /DArch=x64 /DSourceDir=<publish dir> /DOutputDir=<dist dir> slyyshot.iss
; Output: SlyyShot-Setup-<version>-<arch>.exe (names read by the updater, Core/Releases.cs InstallerName).

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\" + Arch
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
; Fixed forever: identifies the installation for updates and uninstall.
AppId={{7C1F2B6E-5A0B-4C1E-9D3A-6E2F8B1A9C44}
AppName=Slyy Shot
AppVersion={#AppVersion}
AppVerName=Slyy Shot {#AppVersion}
AppPublisher=Wapsol GmbH
AppPublisherURL=https://slyy.ai/tools/shot
AppSupportURL=https://github.com/mySlyy/shot
DefaultDirName={localappdata}\Programs\Slyy Shot
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.19041
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
; The updater runs this silently with /CLOSEAPPLICATIONS: the running app is closed, replaced, restarted ([Run]).
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\src\SlyyShot\Assets\slyyshot.ico
UninstallDisplayIcon={app}\SlyyShot.exe
UninstallDisplayName=Slyy Shot
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename=SlyyShot-Setup-{#AppVersion}-{#Arch}

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Slyy Shot"; Filename: "{app}\SlyyShot.exe"

[Registry]
; "Open with" Slyy Shot for images (APP-03), current user only.
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Slyy Shot"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\shell\open\command"; ValueType: string; ValueData: """{app}\SlyyShot.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".png"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".jpg"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".jpeg"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".tif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".tiff"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".heic"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".gif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\SlyyShot.exe\SupportedTypes"; ValueType: string; ValueName: ".bmp"; ValueData: ""

[Run]
; After an interactive install: checkbox "Launch"; after a silent update: always (relaunch).
Filename: "{app}\SlyyShot.exe"; Description: "Start Slyy Shot"; Flags: nowait postinstall

[Code]
// Uninstall: also remove the Launch at Login entry the app wrote (OPT-05). Settings and shots stay.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Slyy Shot');
end;
