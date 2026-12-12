; CouchKeys installer (Inno Setup 6). One setup for the Host and the Designer.
; Build: "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\CouchKeys.Host.iss
; Requires the publish steps first:
;   dotnet publish src\CouchKeys.Host -c Release -r win-x64 --self-contained true -o publish\host
;   dotnet publish src\CouchKeys.Designer -c Release -r win-x64 --self-contained true -o publish\designer
; Output: publish\installer\CouchKeys-1.0.0-Setup.exe

#define AppName "CouchKeys"
#define AppVersion "1.0.0"
#define HostExe "CouchKeys.Host.exe"
#define DesignerName "CouchKeys Designer"
#define DesignerExe "CouchKeys.Designer.exe"

[Setup]
AppId={{B6E2C1A4-3F7D-4C8B-9A21-5D0E7F3C8A10}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=CouchKeys
DefaultDirName={autopf}\CouchKeys
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish\installer
OutputBaseFilename=CouchKeys-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#HostExe}
SetupIconFile=..\docs\couchkeyslogo.ico
; The Designer is closed by the user, never forced. Restart Manager asks first.
CloseApplications=yes
CloseApplicationsFilter={#DesignerExe}
RestartApplications=no

[Dirs]
; Program Files is read-only for normal users. The Host runs as the signed-in user and saves
; paired iPads here, so this folder stays writable by users.
Name: "{app}\Settings"; Permissions: users-modify

[Tasks]
Name: "startup"; Description: "Start CouchKeys when I sign in to Windows"; Flags: unchecked
Name: "firewall"; Description: "Allow iPads on my private network to connect (asks for permission once)"; GroupDescription: "Network:"
Name: "desktopicon"; Description: "Create desktop shortcuts for CouchKeys and the Designer"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
; Host program files. Settings (paired iPads) and Logs are runtime data and never shipped.
Source: "..\publish\host\*"; DestDir: "{app}"; Excludes: "Games\*,Settings\*,Logs\*,*.pdb,web.config"; Flags: ignoreversion recursesubdirs createallsubdirs
; Game profiles: installed only when missing, so an upgrade never overwrites a user's edits.
; uninsneveruninstall keeps them on uninstall unless the user asks for them to be deleted.
Source: "..\publish\host\Games\*"; DestDir: "{app}\Games"; Flags: onlyifdoesntexist uninsneveruninstall recursesubdirs createallsubdirs
; Designer program files, including its Web folder, in the same folder as the Host.
Source: "..\publish\designer\*"; DestDir: "{app}"; Excludes: "*.pdb,*.xml"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#HostExe}"
Name: "{group}\{#DesignerName}"; Filename: "{app}\{#DesignerExe}"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#HostExe}"; Tasks: desktopicon
Name: "{userdesktop}\{#DesignerName}"; Filename: "{app}\{#DesignerExe}"; Tasks: desktopicon

[Registry]
; Startup entry is per user (HKCU), so no admin rights are needed. Removed on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "CouchKeys"; ValueData: """{app}\{#HostExe}"""; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#HostExe}"; Description: "Start {#AppName} now"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Forget paired iPads. They must pair again after a reinstall.
Type: files; Name: "{app}\Settings\paired-devices.json"
Type: filesandordirs; Name: "{app}\Settings"
Type: filesandordirs; Name: "{app}\Logs"

[Code]
const
  // Registry key from older installs that recorded the firewall rule. Removed on uninstall.
  OldFlagKey = 'Software\CouchKeys';
  // WebView2 Runtime client ID, used by Edge Update to record the installed version.
  WebView2Key = 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebView2Url = 'https://developer.microsoft.com/microsoft-edge/webview2/';

// Stops a running Host. Graceful close first, then a forced stop if it is still running.
// A forced stop can leave a key held down until it is pressed and released physically.
procedure StopHost;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM {#HostExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(3000);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#HostExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

// Runs the Host's hidden firewall switch elevated (one UAC prompt). Returns True on success.
// Declined prompts and failures return False, and the caller reports them.
function RunFirewallHelper(Argument: string): Boolean;
var
  ResultCode: Integer;
begin
  Result := ShellExec('runas', ExpandConstant('{app}\{#HostExe}'), Argument, '', SW_HIDE, ewWaitUntilTerminated, ResultCode)
    and (ResultCode = 0);
end;

// True when the Edge WebView2 Runtime is installed for this machine or this user.
function WebView2Installed: Boolean;
var
  Version: String;
begin
  Result := False;
  if RegQueryStringValue(HKLM32, WebView2Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0') then
    Result := True;
  if (not Result) and RegQueryStringValue(HKCU, WebView2Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0') then
    Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopHost;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('firewall') then
    begin
      if not RunFirewallHelper('--firewall-repair') then
      begin
        MsgBox('The firewall rule was not added because the permission prompt was declined. ' +
          'CouchKeys still works on this PC. Use "Repair firewall rule" in the CouchKeys tray menu to add it later.',
          mbInformation, MB_OK);
      end;
    end;

    // The Designer needs WebView2. Most Windows 10 and 11 PCs already have it.
    if not WebView2Installed then
    begin
      MsgBox('CouchKeys Designer needs the Microsoft Edge WebView2 Runtime, which was not found on this PC.' + #13#10 +
        'Install it from ' + WebView2Url + ' before you open the Designer.', mbInformation, MB_OK);
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
  Answer: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    StopHost;
    // The uninstaller runs elevated, so the Host removes its rule directly. The rule has the
    // CouchKeys-only name, and removing a rule that does not exist is harmless. This also covers
    // a rule added later from the tray menu.
    Exec(ExpandConstant('{app}\{#HostExe}'), '--firewall-remove', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;

  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteKeyIncludingSubkeys(HKCU, OldFlagKey);

    // Game profiles are kept unless the user explicitly asks to delete them.
    if DirExists(ExpandConstant('{app}\Games')) then
    begin
      Answer := MsgBox('Also delete your game profiles in ' + ExpandConstant('{app}\Games') + '?' + #13#10 +
        'Choose No to keep them for a future install.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2);
      if Answer = IDYES then
      begin
        DelTree(ExpandConstant('{app}\Games'), True, True, True);
      end;
    end;
  end;
end;
