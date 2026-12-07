#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif

[Setup]
AppId={{7A9A8B2E-4D1B-4F3C-9C84-3E2B61F82A10}
AppName=KeySound
AppVersion={#AppVersion}
AppMutex=Local\KeySound_SingleInstance_Mutex
AppPublisher=KeySound
AppPublisherURL=https://github.com/ayanraza0003/KeySound
AppSupportURL=https://github.com/ayanraza0003/KeySound
DefaultDirName={autopf}\KeySound
DefaultGroupName=KeySound
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputDir=..\publish\installer
OutputBaseFilename=KeySound-Setup-{#AppVersion}
SetupIconFile=..\Assets\KeySound.ico
UninstallDisplayIcon={app}\KeySound.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\KeySound"; Filename: "{app}\KeySound.exe"
Name: "{group}\{cm:UninstallProgram,KeySound}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\KeySound"; Filename: "{app}\KeySound.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "KeySound"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\KeySound.exe"; Description: "{cm:LaunchProgram,KeySound}"; Flags: nowait postinstall skipifsilent
