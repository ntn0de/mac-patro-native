; Unsigned development setup. Signing requires an approved certificate/release process.
#ifndef AppVersion
  #error AppVersion must be supplied by build.ps1
#endif
#ifndef PayloadDir
  #error PayloadDir must be supplied by build.ps1
#endif
#ifndef OutputDir
  #error OutputDir must be supplied by build.ps1
#endif

[Setup]
AppId=Patro.Windows
AppName=Patro
AppVersion={#AppVersion}
AppVerName=Patro {#AppVersion}
DefaultDirName={localappdata}\Programs\Patro
DisableDirPage=yes
DefaultGroupName=Patro
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
; Technical Windows 10 1607 floor; supported editions depend on Microsoft's .NET/OS lifecycle.
MinVersion=10.0.14393
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=Patro-{#AppVersion}-win-x64-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\Patro.Windows\Assets\Patro.ico
UninstallDisplayIcon={app}\Patro.exe
; Shared with App.cs. Ask the user to quit; never kill a portable instance.
AppMutex=Local\Patro.Windows
CloseApplications=yes
CloseApplicationsFilter=Patro.exe,Patro.dll
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; Flags: unchecked

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Patro"; Filename: "{app}\Patro.exe"
Name: "{userdesktop}\Patro"; Filename: "{app}\Patro.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Patro.exe"; Description: "Launch Patro"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    { Only remove this installation's exact startup command, not a portable copy. }
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Patro', Command) then
      if (CompareText(Command, '"' + ExpandConstant('{app}\Patro.exe') + '"') = 0) or
         (CompareText(Command, '"' + ExpandConstant('{app}\Patro.exe') + '" --background') = 0) then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Patro');
  end;
end;

{ No UninstallDelete: user cache/settings under the local Patro data folder are retained. }
