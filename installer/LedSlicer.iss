#ifndef PublishDir
  #error PublishDir must point to a complete self-contained Windows publish directory.
#endif
#define AppVersion "0.2.1"
[Setup]
AppId={{8F9C8766-6AA9-4739-8CF6-35266E720F3B}
AppName=Led Slicer
AppVersion={#AppVersion}
AppPublisher=Nikolay Kozyr / LEDBELL
AppPublisherURL=https://www.ledbell.com
AppSupportURL=https://t.me/digitalbudda
AppUpdatesURL=https://github.com/knvnano/led-slicer/releases
DefaultDirName={localappdata}\Programs\LedSlicer
DefaultGroupName=Led Slicer
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\LedSlicer.Desktop.exe
SetupIconFile=..\src\LedSlicer.Desktop\Assets\LedSlicer.ico
LicenseFile=..\LICENSE
OutputDir=..\artifacts\releases
OutputBaseFilename=LedSlicer-{#AppVersion}-win-x64-Setup
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
[Icons]
Name: "{group}\Led Slicer"; Filename: "{app}\LedSlicer.Desktop.exe"
Name: "{autodesktop}\Led Slicer"; Filename: "{app}\LedSlicer.Desktop.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\LedSlicer.Desktop.exe"; Description: "{cm:LaunchProgram,Led Slicer}"; Flags: nowait postinstall skipifsilent
