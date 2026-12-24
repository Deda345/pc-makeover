; Makes GlassStart-Setup.exe. Run installer\build.ps1, not this file directly.
; For one person, without admin rights. It changes no Windows settings: only a startup shortcut and its own folder.
#define V "1.0.0"
[Setup]
AppId={{6B0E5C1E-3B0B-4D4B-9C0A-5F1A7C2D9E11}
AppName=Glass Start
AppVersion={#V}
AppPublisher=Deda345
AppPublisherURL=https://github.com/Deda345/pc-makeover
DefaultDirName={localappdata}\Programs\Glass Start
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
LicenseFile=..\..\LICENSE
SetupIconFile=glass.ico
UninstallDisplayIcon={app}\glass.ico
OutputDir=out
OutputBaseFilename=GlassStart-Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; The program closes itself (see below). Windows' own way of asking would play the goodbye.
CloseApplications=no

[Messages]
WelcomeLabel2=This gives Windows 11 a glass start menu and a welcome and goodbye animation.%n%nIt does not need admin rights. You can remove it any time in Settings > Apps, and the normal Windows menu is back at once.

[Tasks]
Name: startup; Description: "Start with Windows"
Name: welcome; Description: "Welcome animation when I unlock or sign in"
Name: bye; Description: "Goodbye animation when I shut down or restart"
Name: sound; Description: "Voice and sound in the welcome animation"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "..\fonts\*"; DestDir: "{app}\fonts"; Flags: ignoreversion
Source: "..\intro-other.wav"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bye-other.wav"; DestDir: "{app}"; Flags: ignoreversion
Source: "glass.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Glass Start"; Filename: "{app}\GlassStart.exe"; IconFilename: "{app}\glass.ico"
Name: "{userstartup}\Glass Start"; Filename: "{app}\GlassStart.exe"; IconFilename: "{app}\glass.ico"; Tasks: startup

[InstallDelete]
Type: files; Name: "{userstartup}\Glass Start.lnk"; Tasks: not startup

[Run]
Filename: "{app}\GlassStart.exe"; Parameters: "--set WelcomeOn={code:On|welcome} WelcomeSound={code:On|sound} GoodbyeOn={code:On|bye}"; Flags: waituntilterminated
Filename: "{app}\GlassStart.exe"; Description: "Start it now (then press the Windows key)"; Flags: nowait postinstall skipifsilent

[Code]
function On(Task: String): String;
begin
  if WizardIsTaskSelected(Task) then Result := 'true' else Result := 'false';
end;

{ Asks the installed copy to close and waits until its files are free. A copy from another folder is left alone. }
procedure CloseIt;
var Code, N: Integer; Exe, Tmp: String;
begin
  Exe := ExpandConstant('{app}\GlassStart.exe'); Tmp := Exe + '.free';
  if not FileExists(Exe) then exit;
  Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  for N := 1 to 40 do begin
    if RenameFile(Exe, Tmp) then begin RenameFile(Tmp, Exe); exit; end;
    Sleep(250);
  end;
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseIt; Result := '';
end;
procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then CloseIt;
  if (Step = usPostUninstall) and DirExists(ExpandConstant('{localappdata}\Glass Start')) and not UninstallSilent then
    if MsgBox('Also delete your Glass Start settings?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{localappdata}\Glass Start'), True, True, True);
end;
