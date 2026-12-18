; Inno Setup script for My Folder Info.
;
; Build through installer\build-installer.ps1 (recommended), or open this file in
; Inno Setup and compile it after running the publish step into the default
; artifacts\publish\win-x64 folder. Inno Setup 6.5+ is required (7.x recommended).
;
; MySourceDir, MyOutputDir, MyAppVersion and MyVersionQuad can be overridden
; from the command line with /DName=Value.

#define MyAppName "My Folder Info"
#define MyAppExeName "MyFolderInfo.exe"

#ifndef MyAppVersion
  #define MyAppVersion "2.1.2"
#endif
#ifndef MyVersionQuad
  #define MyVersionQuad "2.1.2.0"
#endif
#ifndef MySourceDir
  #define MySourceDir "..\artifacts\publish\win-x64"
#endif
#ifndef MyOutputDir
  #define MyOutputDir "..\artifacts\dist"
#endif

[Setup]
; Stable application identity: keep this value unchanged so upgrades replace the
; previous version instead of installing side by side.
AppId={{B9C9C4B4-AD26-40D2-9B1D-E250BFCA580F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=MyFolderInfo
VersionInfoVersion={#MyVersionQuad}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
VersionInfoDescription={#MyAppName} Setup
VersionInfoCompany=MyFolderInfo
VersionInfoCopyright=Copyright (C) MyFolderInfo
; The app stores Config.xml / Options.xml / Events.xml next to the executable,
; so it must be installed where a normal user can write. A per-user install
; under LocalAppData avoids UAC entirely and keeps those files writable.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\My Folder Info
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
AllowNoIcons=yes
UsePreviousAppDir=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
OutputDir={#MyOutputDir}
OutputBaseFilename=MyFolderInfo-Setup-{#MyAppVersion}-x64
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AppMutex=Local\MyFolderInfo.SingleInstance

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "vietnamese"; MessagesFile: "Languages\Vietnamese.isl"

[Tasks]
; Checked by default: the installer creates a Desktop shortcut as well as the
; Start Menu one. Users can still clear it in the wizard or pass /NOICONS.
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Application binaries plus Languages\ and Images\. Config.xml, Options.xml and
; Events.xml are excluded here and listed separately so upgrades never overwrite
; the user's existing settings.
Source: "{#MySourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "Config.xml,Options.xml,Events.xml"
Source: "{#MySourceDir}\Config.xml"; DestDir: "{app}"; Flags: onlyifdoesntexist
Source: "{#MySourceDir}\Options.xml"; DestDir: "{app}"; Flags: onlyifdoesntexist
Source: "{#MySourceDir}\Events.xml"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Scans folders, builds folder trees, searches and compares them."
Name: "{autoprograms}\{#MyAppName}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Scans folders, builds folder trees, searches and compares them."; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Atomic saves leave .bak files next to Config.xml / Options.xml / Events.xml.
Type: files; Name: "{app}\*.bak"
Type: files; Name: "{app}\*.tmp"
