; Veers Academy API - Windows service installer (Inno Setup 6.3+)
;
; Build with installer\Api\build-installer.ps1 (publishes the API, then compiles this script).
;
; Updating: run a newer setup over an existing install. It keeps the install folder,
; database settings (appsettings.Production.json), the JWT key and Backups, stops the
; service, replaces the program files and starts the service again. Silent update:
;   VeersAcademyApi-Setup-x.y.z.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
;
; Antivirus friendliness: plain Inno Setup stub (no UPX or other packers), full version
; info, no downloads, no scripts run from temp folders; only sc.exe, net.exe, netsh.exe
; and icacls.exe from System32 are called. Sign it (see build-installer.ps1) to avoid
; SmartScreen warnings.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "publish"
#endif
#ifndef OutputDir
  #define OutputDir "Output"
#endif

#define AppName "Veers Academy API"
#define Publisher "Veers Academy"
#define ServiceName "VeersAcademyApi"
#define ExeName "TuitionManagement.Api.exe"

[Setup]
; Never change AppId: it is what makes a newer setup upgrade the existing install.
AppId={{6F2B8C3E-4A1D-4E7B-9C25-3D8E1F0A7B64}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#Publisher}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
VersionInfoCopyright=Copyright (C) {#Publisher}
DefaultDirName={autopf}\Veers Academy\API
; On an upgrade the previous folder is reused and the folder page is skipped.
DisableDirPage=auto
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename=VeersAcademyApi-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#ExeName}
; The service is stopped by the script below, not by Restart Manager.
CloseApplications=no
RestartApplications=no
SetupLogging=yes
#ifdef SignToolName
SignTool={#SignToolName}
SignedUninstaller=yes
#endif

[Tasks]
Name: "firewall"; Description: "Allow the API through Windows Firewall (Private and Domain networks)"; GroupDescription: "Network access for the mobile app:"
Name: "firewall\public"; Description: "Also allow it on Public networks"; GroupDescription: "Network access for the mobile app:"; Flags: unchecked

[Files]
; Settings, the JWT key and backups are per-machine data: never shipped, never overwritten.
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "appsettings.Production.json,appsettings.Development.json,jwt-signing.key,\Backups\*,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Code]
const
  ServiceName = '{#ServiceName}';
  FirewallRule = '{#AppName}';
  ConfigName = 'appsettings.Production.json';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F2B8C3E-4A1D-4E7B-9C25-3D8E1F0A7B64}_is1';

var
  DbPage: TInputQueryWizardPage;
  PortPage: TInputQueryWizardPage;
  ServiceStarted: Boolean;

function RunSystemTool(const Exe, Params: String): Integer;
begin
  if not Exec(ExpandConstant('{sys}\') + Exe, Params, '', SW_HIDE, ewWaitUntilTerminated, Result) then
    Result := -1;
  Log(Format('%s %s -> %d', [Exe, Params, Result]));
end;

function ServiceExists(): Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\' + ServiceName);
end;

{ Folder of the exe the existing service runs, e.g. a manual install in C:\VeersAcademyApi. }
function ExistingServiceDir(): String;
var
  ImagePath: String;
begin
  Result := '';
  if RegQueryStringValue(HKLM, 'SYSTEM\CurrentControlSet\Services\' + ServiceName, 'ImagePath', ImagePath) then
  begin
    StringChangeEx(ImagePath, '"', '', True);
    Result := ExtractFileDir(ImagePath);
  end;
end;

function ConfigPath(): String;
begin
  Result := ExpandConstant('{app}\') + ConfigName;
end;

{ Settings from an install made before this setup existed, to carry over instead of asking. }
function LegacyConfigPath(): String;
var
  Dir: String;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\appsettings.json')) then
    Result := ExpandConstant('{app}\appsettings.json')
  else
  begin
    Dir := ExistingServiceDir();
    if (Dir <> '') and FileExists(AddBackslash(Dir) + 'appsettings.json') then
      Result := AddBackslash(Dir) + 'appsettings.json';
  end;
end;

function NeedsSettings(): Boolean;
begin
  Result := (not FileExists(ConfigPath())) and (LegacyConfigPath() = '');
end;

function JsonEscape(const S: String): String;
begin
  Result := S;
  StringChangeEx(Result, '\', '\\', True);
  StringChangeEx(Result, '"', '\"', True);
end;

{ Quotes a connection-string value that contains separators or quotes. }
function ConnValue(const S: String): String;
begin
  Result := S;
  if (Pos(';', S) > 0) or (Pos('"', S) > 0) or (Pos('''', S) > 0) or (Pos('=', S) > 0)
     or (Trim(S) <> S) then
  begin
    StringChangeEx(Result, '"', '""', True);
    Result := '"' + Result + '"';
  end;
end;

function InitializeSetup(): Boolean;
var
  Installed: String;
  InstalledVer, ThisVer: Int64;
begin
  Result := True;
  if RegQueryStringValue(HKLM, UninstallKey, 'DisplayVersion', Installed) and
     StrToVersion(Installed, InstalledVer) and StrToVersion('{#AppVersion}', ThisVer) and
     (ComparePackedVersion(ThisVer, InstalledVer) < 0) then
  begin
    Result := SuppressibleMsgBox(
      'Version ' + Installed + ' is already installed, which is newer than this setup ({#AppVersion}).' + #13#10#13#10 +
      'Do you want to downgrade?', mbConfirmation, MB_YESNO, IDNO) = IDYES;
  end;
end;

procedure InitializeWizard();
begin
  DbPage := CreateInputQueryPage(wpSelectTasks,
    'Database connection', 'Which MySQL database should the API use?',
    'Enter the MySQL connection details. They are saved to ' + ConfigName +
    ' in the install folder and kept on every update.');
  DbPage.Add('Server (host name or IP):', False);
  DbPage.Add('Database:', False);
  DbPage.Add('User:', False);
  DbPage.Add('Password:', True);
  DbPage.Values[0] := 'localhost';
  DbPage.Values[1] := 'TuitionManagementDB';
  DbPage.Values[2] := 'root';

  PortPage := CreateInputQueryPage(DbPage.ID,
    'Ports', 'Network ports',
    'The defaults are usually right. The mobile app connects to http://<this computer''s IP>:<API port>.');
  PortPage.Add('MySQL port:', False);
  PortPage.Add('API port:', False);
  PortPage.Values[0] := '3306';
  PortPage.Values[1] := '5180';
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := ((PageID = DbPage.ID) or (PageID = PortPage.ID)) and not NeedsSettings();
end;

function ValidPort(const S: String): Boolean;
var
  P: Integer;
begin
  P := StrToIntDef(Trim(S), 0);
  Result := (P >= 1) and (P <= 65535);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = DbPage.ID then
  begin
    if (Trim(DbPage.Values[0]) = '') or (Trim(DbPage.Values[1]) = '') or (Trim(DbPage.Values[2]) = '') then
    begin
      MsgBox('Enter the server, database and user.', mbError, MB_OK);
      Result := False;
    end;
  end
  else if CurPageID = PortPage.ID then
  begin
    if not (ValidPort(PortPage.Values[0]) and ValidPort(PortPage.Values[1])) then
    begin
      MsgBox('Ports must be numbers from 1 to 65535.', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo;
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
  Result := Result + NewLine + NewLine + 'Settings:' + NewLine;
  if FileExists(ConfigPath()) then
    Result := Result + Space + 'Keep the existing settings (' + ConfigName + ')'
  else if LegacyConfigPath() <> '' then
    Result := Result + Space + 'Carry over settings from ' + LegacyConfigPath()
  else
    Result := Result + Space + 'Server: ' + Trim(DbPage.Values[0]) + ':' + Trim(PortPage.Values[0]) + NewLine +
      Space + 'Database: ' + Trim(DbPage.Values[1]) + NewLine +
      Space + 'User: ' + Trim(DbPage.Values[2]) + NewLine +
      Space + 'API port: ' + Trim(PortPage.Values[1]);
  Result := Result + NewLine + NewLine + 'Windows service:' + NewLine + Space + ServiceName;
  if ServiceExists() then
    Result := Result + ' (stopped during the update, then started again)';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Legacy: String;
begin
  Result := '';
  if ServiceExists() then
  begin
    RunSystemTool('net.exe', 'stop ' + ServiceName);
    { Give the process a moment to exit and release its files. }
    Sleep(2000);
  end;

  { Carry settings from a manual install over before its appsettings.json is replaced. }
  if not FileExists(ConfigPath()) then
  begin
    Legacy := LegacyConfigPath();
    if Legacy <> '' then
    begin
      ForceDirectories(ExpandConstant('{app}'));
      if FileCopy(Legacy, ConfigPath(), True) then
        Log('Carried settings over from ' + Legacy)
      else
        Result := 'Could not copy the existing settings from ' + Legacy + '.';
    end;
  end;
end;

procedure WriteSettings();
var
  Lines: TArrayOfString;
  Conn: String;
begin
  Conn := 'Server=' + ConnValue(Trim(DbPage.Values[0])) +
          ';Port=' + Trim(PortPage.Values[0]) +
          ';Database=' + ConnValue(Trim(DbPage.Values[1])) +
          ';User Id=' + ConnValue(Trim(DbPage.Values[2])) +
          ';Password=' + ConnValue(DbPage.Values[3]) + ';';

  SetArrayLength(Lines, 7);
  Lines[0] := '{';
  Lines[1] := '  "ConnectionStrings": {';
  Lines[2] := '    "DefaultConnection": "' + JsonEscape(Conn) + '"';
  Lines[3] := '  },';
  Lines[4] := '  "Urls": "http://0.0.0.0:' + Trim(PortPage.Values[1]) + '"';
  Lines[5] := '}';
  Lines[6] := '';
  if not SaveStringsToUTF8File(ConfigPath(), Lines, False) then
    RaiseException('Could not write ' + ConfigPath());
end;

procedure ConfigureService();
var
  BinPath: String;
begin
  BinPath := 'binPath= "\"' + ExpandConstant('{app}\{#ExeName}') + '\""';
  if ServiceExists() then
    RunSystemTool('sc.exe', 'config ' + ServiceName + ' ' + BinPath +
      ' start= delayed-auto DisplayName= "{#AppName}"')
  else
    RunSystemTool('sc.exe', 'create ' + ServiceName + ' ' + BinPath +
      ' start= delayed-auto DisplayName= "{#AppName}"');

  RunSystemTool('sc.exe', 'description ' + ServiceName +
    ' "Veers Academy tuition management API for the mobile app."');
  { Restart automatically if it stops unexpectedly, e.g. MySQL was not up yet. }
  RunSystemTool('sc.exe', 'failure ' + ServiceName +
    ' reset= 86400 actions= restart/5000/restart/15000/restart/60000');
end;

procedure ConfigureFirewall();
var
  Profiles: String;
begin
  RunSystemTool('netsh.exe', 'advfirewall firewall delete rule name="' + FirewallRule + '"');
  if WizardIsTaskSelected('firewall') then
  begin
    Profiles := 'private,domain';
    if WizardIsTaskSelected('firewall\public') then Profiles := 'any';
    RunSystemTool('netsh.exe', 'advfirewall firewall add rule name="' + FirewallRule +
      '" dir=in action=allow enable=yes profile=' + Profiles +
      ' program="' + ExpandConstant('{app}\{#ExeName}') + '"');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if not FileExists(ConfigPath()) then WriteSettings();
    { The settings hold the database password: SYSTEM and Administrators only. }
    RunSystemTool('icacls.exe', '"' + ConfigPath() + '" /inheritance:r /grant:r *S-1-5-18:(F) *S-1-5-32-544:(F)');

    ConfigureService();
    ConfigureFirewall();

    ServiceStarted := RunSystemTool('net.exe', 'start ' + ServiceName) = 0;
    if not ServiceStarted then
      SuppressibleMsgBox('The service was installed but did not start.' + #13#10#13#10 +
        'Check the settings in ' + ConfigPath() + ' and the Application log in Event Viewer, ' +
        'then start "{#AppName}" from Services.', mbError, MB_OK, IDOK);
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and ServiceStarted then
    WizardForm.FinishedLabel.Caption :=
      'The {#AppName} service ({#AppVersion}) is installed and running. It starts automatically with Windows.' +
      #13#10#13#10 + 'Settings: ' + ConfigPath() + #13#10#13#10 +
      'To update later, run a newer setup: your settings are kept.' + #13#10#13#10 + 'Click Finish to exit Setup.';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    RunSystemTool('net.exe', 'stop ' + ServiceName);
    RunSystemTool('sc.exe', 'delete ' + ServiceName);
    RunSystemTool('netsh.exe', 'advfirewall firewall delete rule name="' + FirewallRule + '"');
    Sleep(2000);
  end;
end;
