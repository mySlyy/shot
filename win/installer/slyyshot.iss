; Slyy Shot for Windows: per-user installer (spec REL-04), no admin rights for the app itself; only a missing
; .NET 10 Desktop Runtime (machine-wide, Microsoft installer) asks once for elevation.
; Built by .github/workflows/slyy-shot-win.yml:
;   ISCC /DAppVersion=0.1.0 /DArch=x64 /DSourceDir=<publish dir> /DOutputDir=<dist dir>
;        /DDotnetVersion=10.0.n /DDotnetUrl=<runtime installer url> /DDotnetSha256=<sha256> slyyshot.iss
; Output: SlyyShot-Setup-<version>-<arch>.exe (names read by the updater, Core/Releases.cs InstallerName).
; SlyyShot.exe is framework-dependent: when the .NET 10 Desktop Runtime (matching Arch) is missing, setup
; downloads the runtime pinned by CI, checks its SHA-256 and installs it (one UAC prompt, machine-wide).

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
; Runtime pin: required, set by CI (step "Pin .NET 10 Desktop Runtime"). No default: a build without a
; verified pin must fail, never ship an installer that downloads an unchecked file.
#ifndef DotnetUrl
  #error DotnetUrl missing (pinned .NET 10 Desktop Runtime installer URL)
#endif
#ifndef DotnetSha256
  #error DotnetSha256 missing (SHA-256 of the pinned runtime installer)
#endif
#ifndef DotnetVersion
  #error DotnetVersion missing (version of the pinned runtime, e.g. 10.0.15)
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
; REL-06: side image in ink with the mark, small image = the app icon (win/scripts/make_assets.py); 100 % and 200 %.
WizardImageFile=wizard-100.bmp,wizard-200.bmp
WizardSmallImageFile=wizard-small-100.bmp,wizard-small-200.bmp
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
const
  // Pinned and verified in CI, see header.
  DotnetUrl = '{#DotnetUrl}';
  DotnetSha256 = '{#DotnetSha256}';
  DotnetVersion = '{#DotnetVersion}';
  DotnetMajor = '10.';

// Folder holding the installed Windows Desktop runtimes for this installer's architecture.
// x64 .NET on an ARM64 machine lives in Program Files\dotnet\x64 (emulated), native in Program Files\dotnet.
function DesktopRuntimeDir: String;
begin
  Result := ExpandConstant('{commonpf64}\dotnet');
#if Arch == "x64"
  if IsArm64 then
    Result := Result + '\x64';
#endif
  Result := Result + '\shared\Microsoft.WindowsDesktop.App';
end;

// True when any Microsoft.WindowsDesktop.App 10.x is installed (the app rolls forward to the newest 10.x patch).
function HasDesktopRuntime: Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if FindFirst(DesktopRuntimeDir + '\' + DotnetMajor + '*', FindRec) then
  try
    repeat
      if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
        Result := True;
    until Result or not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

// Before files are copied (also in silent updates): install the runtime when missing.
// Download is refused unless its SHA-256 equals the CI pin (DownloadTemporaryFile raises on mismatch).
// The runtime installer elevates itself (UAC); if the user declines or it fails, setup stops with a message.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ErrorCode: Integer;
begin
  Result := '';
  if HasDesktopRuntime then
    Exit;
  WizardForm.PreparingLabel.Caption := 'Downloading the Microsoft .NET ' + DotnetVersion + ' Desktop Runtime ...';
  try
    DownloadTemporaryFile(DotnetUrl, 'windowsdesktop-runtime.exe', DotnetSha256, nil);
  except
    Result := 'Slyy Shot needs the Microsoft .NET 10 Desktop Runtime. The download failed: ' + GetExceptionMessage;
    Exit;
  end;
  // ShellExec (not Exec): lets Windows show the UAC prompt the runtime installer asks for.
  ShellExec('', ExpandConstant('{tmp}\windowsdesktop-runtime.exe'), '/install /quiet /norestart', '',
    SW_SHOW, ewWaitUntilTerminated, ErrorCode);
  // Result checked on disk, not by exit code: covers declined UAC, reboot-pending (3010) and failures alike.
  if not HasDesktopRuntime then
    Result := 'Slyy Shot needs the Microsoft .NET 10 Desktop Runtime, which could not be installed. ' +
      'Install it from https://dotnet.microsoft.com/download/dotnet/10.0 (".NET Desktop Runtime") and run setup again.';
end;

// Uninstall: also remove the Launch at Login entry the app wrote (OPT-05). Settings and shots stay.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Slyy Shot');
end;
