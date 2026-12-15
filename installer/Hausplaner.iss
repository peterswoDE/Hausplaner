; Inno Setup script for the Hausplaner installer (docs/07-release.md).
; Built by scripts/build-release.ps1:  ISCC /DAppVersion=0.9.0 /DSourceDir=..\build\windows installer\Hausplaner.iss
; Installs per user without admin rights (can be switched to all users in the wizard), registers .hausplan files
; and restarts the app after a silent update install.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\build\windows"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
AppId={{6B2E4C1F-3A9D-4E57-9C2B-8F1D0A7E5B43}
AppName=Hausplaner
AppVersion={#AppVersion}
AppVerName=Hausplaner {#AppVersion}
AppPublisher=Hausplaner
DefaultDirName={autopf}\Hausplaner
DefaultGroupName=Hausplaner
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename=Hausplaner-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\Hausplaner.exe
UninstallDisplayName=Hausplaner

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; Old .NET assemblies of a previous version must not linger next to the new ones.
Type: filesandordirs; Name: "{app}\data_Hausplaner_windows_x86_64"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Hausplaner"; Filename: "{app}\Hausplaner.exe"
Name: "{group}\{cm:UninstallProgram,Hausplaner}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Hausplaner"; Filename: "{app}\Hausplaner.exe"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Classes\.hausplan"; ValueType: string; ValueName: ""; ValueData: "Hausplaner.Projekt"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Hausplaner.Projekt"; ValueType: string; ValueName: ""; ValueData: "Hausplaner-Projekt"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Hausplaner.Projekt\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\Hausplaner.exe,0"
Root: HKA; Subkey: "Software\Classes\Hausplaner.Projekt\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Hausplaner.exe"" ""%1"""

[Run]
; Also runs after a silent install (auto-update), so the app comes back by itself.
Filename: "{app}\Hausplaner.exe"; Description: "{cm:LaunchProgram,Hausplaner}"; Flags: nowait postinstall
