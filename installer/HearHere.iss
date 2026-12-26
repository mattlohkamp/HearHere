; Inno Setup script. build.ps1 compiles it and passes in Version, and Info: intro.txt followed by the license.
; Installs to Program Files for everyone, so Windows asks for an administrator. /CURRENTUSER on the command line
; installs for one user instead, without asking. Upgrades go to the folder chosen the first time.
[Setup]
AppId={{6E0B7C1B-3D0C-4F0E-9C55-5A6A2D3F71E8}
AppName=HearHere
AppVersion={#Version}
AppVerName=HearHere {#Version}
AppPublisher=matt lohkamp
AppPublisherURL=https://github.com/mattlohkamp/HearHere
VersionInfoVersion={#Version}
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline
; Settings are per user. Uninstalling removes those of the user who runs it.
UsedUserAreasWarning=no
DefaultDirName={autopf}\HearHere
DisableDirPage=no
DisableProgramGroupPage=yes
; Shown, not agreed to: the MIT license only has to come with the app.
InfoBeforeFile={#Info}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\src\HearHere.ico
UninstallDisplayIcon={app}\HearHere.exe
OutputDir=..\dist
OutputBaseFilename=HearHere-Setup-{#Version}
Compression=lzma2
SolidCompression=yes
; Only if the running copy didn't close when asked, below.
CloseApplications=force
RestartApplications=no

[Messages]
WizardInfoBefore=Legal stuff
InfoBeforeLabel=
InfoBeforeClickLabel=

[Files]
Source: "..\dist\HearHere.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\HearHere"; Filename: "{app}\HearHere.exe"

[Registry]
; Written by the app's settings; removed with it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "HearHere"; Flags: dontcreatekey uninsdeletevalue
Root: HKCU; Subkey: "Software\HearHere"; ValueType: none; Flags: dontcreatekey uninsdeletekey

[UninstallDelete]
Type: files; Name: "{localappdata}\HearHere\log.txt"
Type: dirifempty; Name: "{localappdata}\HearHere"

[Run]
Filename: "{app}\HearHere.exe"; Description: "Start HearHere"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\HearHere.exe"; Parameters: "--exit"; RunOnceId: "Exit"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\HearHere.exe')) then
    ExecAsOriginalUser(ExpandConstant('{app}\HearHere.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := '';
end;
