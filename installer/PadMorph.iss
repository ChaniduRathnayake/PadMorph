; PadMorph installer (Inno Setup 6.3 or later).
;
;   ISCC /DSourceExe=<published PadMorph.exe> /DOutputDir=<folder> installer\PadMorph.iss
;
; The version comes from the exe, so SharedVersion.cs stays its only source.
; PadMorph keeps PadMorph.xml, themes, icons and sounds beside its exe. Setup
; never writes them, and uninstalling leaves them in place.

#ifndef SourceExe
  #define SourceExe "..\PadMorph.App\bin\Release\net10.0-windows10.0.26100.0\win-x64\publish\PadMorph.exe"
#endif
#ifndef OutputDir
  #define OutputDir "..\Releases"
#endif
#define FullVersion GetVersionNumbersString(SourceExe)
#define AppVer Copy(FullVersion, 1, RPos(".", FullVersion) - 1)

[Setup]
AppId={{6B0C2B0E-8C0B-4B0E-9E57-2F6D1A94C3D7}
AppName=PadMorph
AppVersion={#AppVer}
AppVerName=PadMorph {#AppVer}
AppPublisher=PadMorph
AppPublisherURL=https://github.com/ChaniduRathnayake/PadMorph
VersionInfoVersion={#FullVersion}
DefaultDirName={autopf}\PadMorph
DisableProgramGroupPage=yes
PrivilegesRequired=admin
; /CURRENTUSER on the command line installs without administrator rights.
PrivilegesRequiredOverridesAllowed=commandline
; This is the x64 build. ARM64 PCs need the win-arm64 one.
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.17763
SetupIconFile=..\PadMorph.App\Resources\PadMorph.ico
WizardSmallImageFile=..\PadMorph.App\Resources\PadMorph-icon.png
UninstallDisplayIcon={app}\PadMorph.exe
WizardStyle=modern
; The exe is already compressed, so stronger settings only cost time.
Compression=zip/3
; PadMorph can close to the tray, so CloseIfRunning below closes it instead.
CloseApplications=no
OutputDir={#OutputDir}
OutputBaseFilename=PadMorph-{#AppVer}-win-x64-Setup

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "PadMorph.exe"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\PadMorph"; Filename: "{app}\PadMorph.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\PadMorph"; Filename: "{app}\PadMorph.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\PadMorph.exe"; Description: "{cm:LaunchProgram,PadMorph}"; Flags: nowait postinstall skipifsilent

[Code]
function InUse(const Exe: String): Boolean;
var
  F: TFileStream;
begin
  Result := False;
  if not FileExists(Exe) then Exit;
  try
    F := TFileStream.Create(Exe, fmOpenReadWrite);
    F.Free;
  except
    Result := True;
  end;
end;

{ Closes the installed copy when it runs. A PadMorph running from another
  folder is left alone. True when the exe is free. }
function CloseIfRunning: Boolean;
var
  Exe: String;
  Code, I: Integer;
begin
  Exe := ExpandConstant('{app}\PadMorph.exe');
  if InUse(Exe) then
  begin
    Exec(Exe, '--exit', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code);
    for I := 1 to 20 do
    begin
      if not InUse(Exe) then Break;
      Sleep(500);
    end;
  end;
  Result := not InUse(Exe);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseIfRunning then
    Result := 'PadMorph is still running. Close it from its tray icon, then try again.';
end;

function InitializeUninstall: Boolean;
begin
  Result := CloseIfRunning;
  if not Result then
    SuppressibleMsgBox('PadMorph is still running. Close it from its tray icon, then uninstall again.',
      mbError, MB_OK, IDOK);
end;

{ Start at Login is a scheduled task. It goes only when it starts this copy,
  since a portable PadMorph registers a task of the same name. }
procedure RemoveLogonTask;
var
  Service, Folder, Action: Variant;
begin
  try
    Service := CreateOleObject('Schedule.Service');
    Service.Connect;
    Folder := Service.GetFolder('\');
    Action := Folder.GetTask('PadMorph').Definition.Actions.Item(1);
    if CompareText(Action.Path, ExpandConstant('{app}\PadMorph.exe')) = 0 then
      Folder.DeleteTask('PadMorph', 0);
  except
    Log('No logon task removed: ' + GetExceptionMessage);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then RemoveLogonTask;
end;
