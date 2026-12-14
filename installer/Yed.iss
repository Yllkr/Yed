; Yed setup. Build with installer\build.ps1, which publishes the app first.
#ifndef AppVersion
  #error Run installer\build.ps1 instead of compiling this file directly.
#endif
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"
; Official driver release, checked against this hash after download.
#define DriverUrl "https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe"
#define DriverSha256 "89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a"

[Setup]
AppId={{7B1E0C5A-3C0B-4C55-9C0E-5945444D4944}
AppName=Yed
AppVersion={#AppVersion}
AppPublisher=Laith Alahmady
AppPublisherURL=https://github.com/Yllkr/Yed
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Yed
DisableProgramGroupPage=yes
; Per user, so Yed itself needs no admin rights. Only the driver's own installer asks for them.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
UsePreviousTasks=no
CloseApplications=no
OutputDir=..\dist
OutputBaseFilename=Yed-Setup-{#AppVersion}
SetupIconFile=..\src\Yad\Assets\yed.ico
UninstallDisplayIcon={app}\Yed.exe
UninstallDisplayName=Yed
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"

[CustomMessages]
en.DriverGroup=Needed by Yed:
ar.DriverGroup=مطلوب لتشغيل Yed:
en.DriverTask=Install the ViGEmBus driver (about 6 MB download, Windows will ask for permission)
ar.DriverTask=ركّب درايفر ViGEmBus (تنزيل 6 ميقا تقريباً، والويندوز بيطلب موافقتك)
en.StartupTask=Start Yed with Windows
ar.StartupTask=شغّل Yed مع الويندوز
en.DriverFailed=The ViGEmBus driver could not be downloaded, so games won't see a virtual controller yet. Yed will still be installed. Run this setup again later to add the driver.
ar.DriverFailed=ما قدرنا ننزّل درايفر ViGEmBus، فالألعاب ما راح تشوف اليد الوهمية للحين. بيتركّب Yed عادي، وشغّل ملف التركيب مرة ثانية بعدين عشان تضيف الدرايفر.
en.CloseYed=Yed is still running. Right-click its icon next to the clock, choose Exit, then try again.
ar.CloseYed=Yed للحين شغال. كلك يمين على أيقونته جنب الساعة، واختار اطلع، وجرّب مرة ثانية.
en.DeleteSettings=Also delete your Yed profiles and settings?
ar.DeleteSettings=تبي تمسح بروفايلات وإعدادات Yed بعد؟

[Tasks]
Name: "driver"; Description: "{cm:DriverTask}"; GroupDescription: "{cm:DriverGroup}"; Check: DriverMissing
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked; Check: not StartupEnabled
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\app\Yad.exe"; DestDir: "{app}"; DestName: "Yed.exe"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Yed"; Filename: "{app}\Yed.exe"
Name: "{autodesktop}\Yed"; Filename: "{app}\Yed.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Yed.exe"; Description: "{cm:LaunchProgram,Yed}"; Flags: nowait postinstall skipifsilent

[Code]
const EVENT_MODIFY_STATE = 2;
function OpenEvent(Access: DWORD; Inherit: BOOL; Name: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Handle: THandle): BOOL; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL; external 'CloseHandle@kernel32.dll stdcall';

var DriverReady: Boolean;

function DriverMissing: Boolean;
begin
  Result := not RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\ViGEmBus');
end;

function StartupEnabled: Boolean;
begin
  Result := RegValueExists(HKCU, '{#RunKey}', 'Yed') or RegValueExists(HKCU, '{#RunKey}', 'Yad');
end;

{ Asks a running Yed to exit, so it resets the triggers and removes its virtual pad. }
function CloseYed: Boolean;
var H: THandle; I: Integer;
begin
  H := OpenEvent(EVENT_MODIFY_STATE, False, 'Local\Yed.Quit');
  if H <> 0 then begin
    SetEvent(H);
    CloseHandle(H);
  end;
  for I := 1 to 50 do begin
    if not CheckForMutexes('Local\Yed.SingleInstance') then Break;
    Sleep(200);
  end;
  Result := not CheckForMutexes('Local\Yed.SingleInstance');
  if Result then Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseYed then begin
    Result := CustomMessage('CloseYed');
    Exit;
  end;
  if WizardIsTaskSelected('driver') then
    try
      DownloadTemporaryFile('{#DriverUrl}', 'ViGEmBus.exe', '{#DriverSha256}', nil);
      DriverReady := True;
    except
      Log('Driver download failed: ' + GetExceptionMessage);
      SuppressibleMsgBox(CustomMessage('DriverFailed'), mbInformation, MB_OK, IDOK);
    end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
begin
  if CurStep <> ssPostInstall then Exit;
  { A startup entry from another copy is pointed at the installed one. }
  if WizardIsTaskSelected('startup') or StartupEnabled then begin
    RegDeleteValue(HKCU, '{#RunKey}', 'Yad');
    RegWriteStringValue(HKCU, '{#RunKey}', 'Yed', '"' + ExpandConstant('{app}\Yed.exe') + '" --tray');
  end;
  if DriverReady then
    if not ShellExec('', ExpandConstant('{tmp}\ViGEmBus.exe'), '', '', SW_SHOW, ewWaitUntilTerminated, Code) then
      Log('Driver setup did not start: ' + SysErrorMessage(Code));
end;

function InitializeUninstall: Boolean;
begin
  Result := CloseYed;
  if not Result then SuppressibleMsgBox(CustomMessage('CloseYed'), mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Command: String;
begin
  if CurUninstallStep <> usPostUninstall then Exit;
  if RegQueryStringValue(HKCU, '{#RunKey}', 'Yed', Command) and (Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Command)) > 0) then
    RegDeleteValue(HKCU, '{#RunKey}', 'Yed');
  { The ViGEmBus driver stays: other controller apps use it too. }
  if DirExists(ExpandConstant('{userappdata}\Yed')) then
    if SuppressibleMsgBox(CustomMessage('DeleteSettings'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{userappdata}\Yed'), True, True, True);
end;
