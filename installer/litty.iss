; litty Windows installer (Inno Setup 6+)
; Builds a setup EXE that installs the single-file litty.exe, Start Menu shortcut, and uninstaller.
; Silent (winget-friendly): setup.exe /VERYSILENT /NORESTART /SUPPRESSMSGBOXES

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

#ifndef LittySourceDir
  #define LittySourceDir "..\publish\litty"
#endif

#ifndef LittyOutputDir
  #define LittyOutputDir "..\publish\installer"
#endif

#define MyAppName "litty"
#define MyAppPublisher "mike503"
#define MyAppURL "https://github.com/mike503/litty"
#define MyAppExeName "litty.exe"

[Setup]
AppId={{A7C3E8F1-9B2D-4E6A-8C1F-5D0B7A9E3C24}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; Per-user by default (no admin). Users can still elevate if they change the folder.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#LittyOutputDir}
OutputBaseFilename=litty-{#MyAppVersion}-win-x64-setup
SetupIconFile=..\Litty.App\Assets\Icons\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} setup
VersionInfoProductName={#MyAppName}
CloseApplications=yes
RestartApplications=no
ChangesAssociations=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#LittySourceDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Leave %LocalAppData%\litty session/vault data intact on uninstall.
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\*.xml"
