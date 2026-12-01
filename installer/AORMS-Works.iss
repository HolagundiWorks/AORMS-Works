; AORMS-Works — Inno Setup script (per-user, no admin). AORMS-Works is its own product: its own AppId and install folder, so it installs beside AORMS-Works
; and AORMS-Works drafting and never replaces them. One payload: AORMS-Works.exe with the operations engine (bbs_engine.dll) and the drawing engine (aorms_cad_host.dll).
; Build via: powershell -File build-installer.ps1

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define MyAppName "AORMS-Works"
#define MyOutName "AORMS-Works-Setup-" + AppVersion
#define MyAppPublisher "Human Centric Works"
#define MyAppPublisherUrl "https://humancentic.works"
#define MyAppExeName "AORMS-Works.exe"
#define MyAppId "{{A20604B5-516D-4A36-AE14-6316F5711A75}"
[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppVerName={#MyAppName} {#AppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppPublisherUrl}
AppSupportURL={#MyAppPublisherUrl}
DefaultDirName={localappdata}\Programs\AORMS-Works
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename={#MyOutName}
SetupIconFile=..\app\AormsWorks\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoCopyright=Copyright © {#MyAppPublisher}, Hospet
LicenseFile=..\LICENSE
ChangesAssociations=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\*"; Excludes: "runtime\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; The project file (.acly) opens in AORMS-Works (docs/ACLY-PROJECT-FILE.md). Written without createvalueifdoesntexist, so AORMS-Works takes the association
; when it is installed after AORMS-Works; uninstalling AORMS-Works removes only its own ProgID.
Root: HKCU; Subkey: "Software\Classes\.acly"; ValueType: string; ValueName: ""; ValueData: "AORMS-Works.Project"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\AORMS-Works.Project"; ValueType: string; ValueName: ""; ValueData: "AORMS-Works project"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\AORMS-Works.Project\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"
Root: HKCU; Subkey: "Software\Classes\AORMS-Works.Project\shell"; ValueType: string; ValueName: ""; ValueData: "open"
Root: HKCU; Subkey: "Software\Classes\AORMS-Works.Project\shell\open"; ValueType: string; ValueName: ""; ValueData: "Open"
Root: HKCU; Subkey: "Software\Classes\AORMS-Works.Project\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]
{ AORMS-Works may be running without a window as the AI host (AORMS-Works.exe --ai-host). It holds the program files open, so it is stopped before files
  are replaced or removed. Only AORMS-Works.exe is matched: a AORMS-Works AI host (AORMS-Works.exe) is not touched. A window is left to Setup's usual
  "close the applications" step. }
procedure StopHeadlessAiHost;
var
  Code: Integer;
begin
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -Command "Get-CimInstance Win32_Process | Where-Object { $_.Name -eq ''AORMS-Works.exe'' -and $_.CommandLine -like ''*--ai-host*'' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }"',
    '', SW_HIDE, ewWaitUntilTerminated, Code) then
    Log('Could not run PowerShell to stop a headless AORMS-Works AI host.');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopHeadlessAiHost;
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  StopHeadlessAiHost;
  Result := True;
end;
