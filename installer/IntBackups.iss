; Per-user installer (no admin prompt). Built by scripts/package.ps1:
;   ISCC /DAppVersion=x.y.z /DSourceDir=<publish folder> installer\IntBackups.iss
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif
#define AppExe "IntBackups.Desktop.exe"

[Setup]
AppId={{8F3B6C1E-5B0A-4C52-9A6D-2C7E1D4B9A31}
AppName=IntBackups
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\IntBackups
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename=IntBackups-Setup-{#AppVersion}
SetupIconFile=..\src\IntBackups.Desktop\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Respaldos"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\Respaldos"; Filename: "{app}\{#AppExe}"

[Registry]
; Start at login, hidden in the tray, so scheduled backups run.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "IntBackups"; ValueData: """{app}\{#AppExe}"" --minimized"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir Respaldos"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; The app lives in the tray; stop it so its files can be removed.
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "StopApp"
