; MynaOps — Inno Setup script (per-user, no admin)
; Build via: powershell -File build-installer.ps1
; Build the combined Setup with build-installer.ps1 -CadStage <extracted Windows x64 MynaCAD portable folder>.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define MyAppName "MynaOps"
#ifdef WithCad
  #ifndef CadPayload
    #ifndef CadStage
      #error WithCad needs /DCadPayload=<folder containing ODraft.WinUi.exe>
    #endif
    #define CadPayload CadStage + "\app"
  #endif
  #define MyBundleName "MynaOps and MynaCAD"
  #define MyOutName "MynaOpsCAD-Setup-" + AppVersion
#else
  #define MyBundleName "MynaOps"
  #define MyOutName "O-CoreOp-Setup-" + AppVersion
#endif
#define MyAppPublisher "Human Centric Works"
#define MyAppPublisherUrl "https://humancentic.works"
#define MyAppExeName "O-CoreOp.exe"
#define MyAppId "{{A8F3C2E1-9B4D-4E6A-8C1F-2D7E5A9B0C3D}"
[Setup]
AppId={#MyAppId}
AppName={#MyBundleName}
AppVersion={#AppVersion}
AppVerName={#MyBundleName} {#AppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppPublisherUrl}
AppSupportURL={#MyAppPublisherUrl}
DefaultDirName={localappdata}\Programs\O-CoreOp
DefaultGroupName={#MyBundleName}
UsePreviousAppDir=no
UsePreviousGroup=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename={#MyOutName}
SetupIconFile=..\BBSApp\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyBundleName}
VersionInfoCopyright=Copyright © {#MyAppPublisher}, Hospet
LicenseFile=..\..\LICENSE
ChangesAssociations=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\publish\*"; Excludes: "runtime\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifdef WithCad
; MynaCAD: the portable layout. The folder keeps the old name O-Draft on purpose (an identifier), so an earlier install is replaced in place.
Source: "{#CadPayload}\*"; DestDir: "{localappdata}\Programs\O-Draft"; Flags: ignoreversion recursesubdirs createallsubdirs
#endif

[Registry]
; .osp is no longer a project file (it is imported from File > Open): remove the association earlier installs made. Only this installer wrote these
; keys. Removed before the .acly entries below: Inno Setup applies the entries in order.
Root: HKCU; Subkey: "Software\Classes\.osp"; Flags: deletekey dontcreatekey
Root: HKCU; Subkey: "Software\Classes\OSAS.Project"; Flags: deletekey dontcreatekey
; The project file (.acly) opens in MynaOps (the front door of the MynaOps and MynaCAD pair; docs/ops-first-workflow.md). Written without
; createvalueifdoesntexist so an upgrade replaces what an earlier install left. AORMS-Works installs its own association (AORMS-Works.Project).
Root: HKCU; Subkey: "Software\Classes\.acly"; ValueType: string; ValueName: ""; ValueData: "MynaOps.Project"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\MynaOps.Project"; ValueType: string; ValueName: ""; ValueData: "MynaOps project"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\MynaOps.Project\shell"; ValueType: string; ValueName: ""; ValueData: "open"
Root: HKCU; Subkey: "Software\Classes\MynaOps.Project\shell\open"; ValueType: string; ValueName: ""; ValueData: "Open"
Root: HKCU; Subkey: "Software\Classes\MynaOps.Project\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

[Icons]
Name: "{group}\{#MyBundleName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{#MyBundleName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyBundleName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyBundleName}}"; Flags: nowait postinstall skipifsilent

[InstallDelete]
; Earlier versions installed as AQC-Core / AQCCore.exe. Remove that program so an upgrade leaves one MynaOps behind.
; Settings in %LocalAppData%\AQCCore are not touched: the app copies them to MynaOps on first run.
Type: filesandordirs; Name: "{localappdata}\Programs\AQC-Core"
; Earlier Setups used the old name for the Start menu folder.
Type: filesandordirs; Name: "{userprograms}\O-CoreOp"
Type: files; Name: "{userdesktop}\O-CoreOp.lnk"
; Setups of 1.6.x used the name Falcon for the Start menu folder and the desktop shortcut.
Type: filesandordirs; Name: "{userprograms}\Falcon"
Type: files; Name: "{userdesktop}\Falcon.lnk"
; MynaOps no longer reads the company file, so versions up to 1.6.1 left an office.dll behind that nothing uses.
Type: files; Name: "{app}\office.dll"
Type: files; Name: "{app}\AQCCore.*"
#ifdef WithCad
Type: files; Name: "{group}\MynaOps.lnk"
Type: files; Name: "{group}\MynaCAD.lnk"
Type: files; Name: "{group}\{cm:UninstallProgram,{#MyAppName}}.lnk"
Type: files; Name: "{userdesktop}\MynaOps.lnk"
Type: files; Name: "{userdesktop}\MynaCAD.lnk"
; The two apps used to be installed separately: remove their old Start menu folders and shortcuts (names MynaOps, MynaCAD, Tren, O-Draft).
Type: filesandordirs; Name: "{userprograms}\MynaOps"
Type: filesandordirs; Name: "{userprograms}\MynaCAD"
Type: files; Name: "{userprograms}\MynaCAD.lnk"
Type: files; Name: "{userprograms}\Tren.lnk"
Type: files; Name: "{userprograms}\O-Draft.lnk"
Type: files; Name: "{userdesktop}\Tren.lnk"
#endif

[Code]
{ MynaOps may be running without a window as the AI host (O-CoreOp.exe --ai-host, started by MynaCAD). It holds the program files open, so it is
  stopped before files are replaced or removed. A MynaOps window is left to Setup's usual "close the applications" step. }
procedure StopHeadlessAiHost;
var
  Code: Integer;
begin
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -Command "Get-CimInstance Win32_Process | Where-Object { $_.Name -eq ''O-CoreOp.exe'' -and $_.CommandLine -like ''*--ai-host*'' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }"',
    '', SW_HIDE, ewWaitUntilTerminated, Code) then
    Log('Could not run PowerShell to stop a headless MynaOps AI host.');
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
