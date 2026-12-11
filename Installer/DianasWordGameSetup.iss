; Inno Setup script for Diana's Word Game.
;
; Publish the game first (self-contained, single file). Because the project folder name contains an
; apostrophe, `dotnet publish` must write to a folder whose path does not, for example:
;
;   dotnet publish "Diana'sWordGame\Diana'sWordGame.csproj" -c Release -r win-x64 --self-contained true ^
;       -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
;       -p:EnableCompressionInSingleFile=true -p:DebugType=None -o C:\Temp\dwg-publish
;
; Then compile this script, passing that folder:
;
;   ISCC.exe /DBuildDir=C:\Temp\dwg-publish DianasWordGameSetup.iss
;
; The only thing the game saves is the best score, in %AppData%\DianasWordGame\best.txt, which
; installing, updating and uninstalling never touch.

#define MyAppName "Diana's Word Game"
#define MyAppVersion "1.2"
#define MyAppPublisher "WilBrown Creative"
#define MyAppURL "https://wilbrown.net/dianaswordgame/"
#define MyAppExeName "DianasWordGame.exe"
#ifndef BuildDir
  #define BuildDir "..\publish"
#endif

[Setup]
AppId={{B3E5A2F4-6C1D-4E8A-9F27-5D0C7A41E9B6}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\Dianas Word Game
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=DianasWordGame-Setup
SetupIconFile=..\Diana'sWordGame\DianasWordGame.ico
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#BuildDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
