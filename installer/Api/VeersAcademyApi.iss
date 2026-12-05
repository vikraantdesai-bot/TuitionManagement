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
  LoadedFor: String;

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

{ Existing settings to pre-fill the wizard from: this install's, else a manual install's. }
function SourceConfigPath(): String;
begin
  if FileExists(ConfigPath()) then
    Result := ConfigPath()
  else
    Result := LegacyConfigPath();
end;

function LoadText(const Path: String): String;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := '';
  if LoadStringsFromFile(Path, Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
    begin
      if I > 0 then Result := Result + #13#10;
      Result := Result + Lines[I];
    end;
end;

procedure SaveText(const Path, Text: String);
var
  Lines: TArrayOfString;
begin
  SetArrayLength(Lines, 1);
  Lines[0] := Text;
  if not SaveStringsToUTF8File(Path, Lines, False) then
    RaiseException('Could not write ' + Path);
end;

function JsonEscape(const S: String): String;
begin
  Result := S;
  StringChangeEx(Result, '\', '\\', True);
  StringChangeEx(Result, '"', '\"', True);
end;

function JsonUnescape(const S: String): String;
begin
  Result := S;
  StringChangeEx(Result, '\\', #1, True);
  StringChangeEx(Result, '\"', '"', True);
  StringChangeEx(Result, #1, '\', True);
end;

{ Finds "Key": "value" in JSON text: start and length of the (still escaped) value. }
function FindJsonString(const Text, Key: String; var ValueStart, ValueLen: Integer): Boolean;
var
  I: Integer;
begin
  Result := False;
  I := Pos('"' + Key + '"', Text);
  if I = 0 then Exit;
  I := I + Length(Key) + 2;
  while (I <= Length(Text)) and ((Text[I] = ' ') or (Text[I] = #9) or (Text[I] = #13) or
        (Text[I] = #10) or (Text[I] = ':')) do
    I := I + 1;
  if (I > Length(Text)) or (Text[I] <> '"') then Exit;
  I := I + 1;
  ValueStart := I;
  while (I <= Length(Text)) and (Text[I] <> '"') do
  begin
    if Text[I] = '\' then I := I + 1;
    I := I + 1;
  end;
  if I > Length(Text) then Exit;
  ValueLen := I - ValueStart;
  Result := True;
end;

{ Sets "Key": "Value" in JSON text, adding it at the top of the object if missing. }
function SetJsonString(const Text, Key, Value: String): String;
var
  S, L, P: Integer;
begin
  if FindJsonString(Text, Key, S, L) then
    Result := Copy(Text, 1, S - 1) + JsonEscape(Value) + Copy(Text, S + L, Length(Text))
  else
  begin
    P := Pos('{', Text);
    if Key = 'DefaultConnection' then
      Result := Copy(Text, 1, P) + #13#10 + '  "ConnectionStrings": { "DefaultConnection": "' +
        JsonEscape(Value) + '" },' + Copy(Text, P + 1, Length(Text))
    else
      Result := Copy(Text, 1, P) + #13#10 + '  "' + Key + '": "' + JsonEscape(Value) + '",' +
        Copy(Text, P + 1, Length(Text));
  end;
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

function BuildConnection(): String;
begin
  Result := 'Server=' + ConnValue(Trim(DbPage.Values[0])) +
            ';Port=' + Trim(PortPage.Values[0]) +
            ';Database=' + ConnValue(Trim(DbPage.Values[1])) +
            ';User Id=' + ConnValue(Trim(DbPage.Values[2])) +
            ';Password=' + ConnValue(DbPage.Values[3]) + ';';
end;

procedure AssignConnValue(const Key, Value: String);
begin
  if (Key = 'server') or (Key = 'host') or (Key = 'data source') or (Key = 'datasource') or
     (Key = 'address') or (Key = 'addr') or (Key = 'network address') then
    DbPage.Values[0] := Value
  else if (Key = 'database') or (Key = 'initial catalog') then
    DbPage.Values[1] := Value
  else if (Key = 'user id') or (Key = 'uid') or (Key = 'user') or (Key = 'username') or
          (Key = 'user name') or (Key = 'userid') then
    DbPage.Values[2] := Value
  else if (Key = 'password') or (Key = 'pwd') then
    DbPage.Values[3] := Value
  else if Key = 'port' then
    PortPage.Values[0] := Value;
end;

{ Reads Key=Value;... pairs, honouring "quoted" or 'quoted' values. }
procedure ParseConnection(const Conn: String);
var
  I, Eq, Start, Len: Integer;
  Q: Char;
  Key, Value: String;
begin
  Len := Length(Conn);
  I := 1;
  while I <= Len do
  begin
    Eq := I;
    while (Eq <= Len) and (Conn[Eq] <> '=') and (Conn[Eq] <> ';') do Eq := Eq + 1;
    if Eq > Len then Break;
    if Conn[Eq] = ';' then
    begin
      I := Eq + 1;
      Continue;
    end;
    Key := Lowercase(Trim(Copy(Conn, I, Eq - I)));
    I := Eq + 1;
    while (I <= Len) and (Conn[I] = ' ') do I := I + 1;
    Value := '';
    if (I <= Len) and ((Conn[I] = '"') or (Conn[I] = '''')) then
    begin
      Q := Conn[I];
      I := I + 1;
      while I <= Len do
      begin
        if Conn[I] = Q then
        begin
          if (I < Len) and (Conn[I + 1] = Q) then
          begin
            Value := Value + Q;
            I := I + 2;
          end
          else
          begin
            I := I + 1;
            Break;
          end;
        end
        else
        begin
          Value := Value + Conn[I];
          I := I + 1;
        end;
      end;
      while (I <= Len) and (Conn[I] <> ';') do I := I + 1;
    end
    else
    begin
      Start := I;
      while (I <= Len) and (Conn[I] <> ';') do I := I + 1;
      Value := Trim(Copy(Conn, Start, I - Start));
    end;
    I := I + 1;
    AssignConnValue(Key, Value);
  end;
end;

{ Port of the first URL in "Urls", e.g. http://0.0.0.0:5180 -> 5180. }
function UrlPort(const Urls: String): String;
var
  U: String;
  I: Integer;
begin
  Result := '';
  U := Urls;
  I := Pos(';', U);
  if I > 0 then U := Copy(U, 1, I - 1);
  I := Length(U);
  while (I > 0) and (U[I] <> ':') do I := I - 1;
  if I = 0 then Exit;
  I := I + 1;
  while (I <= Length(U)) and (U[I] >= '0') and (U[I] <= '9') do
  begin
    Result := Result + U[I];
    I := I + 1;
  end;
end;

{ Fills the wizard pages from the existing settings, once per install folder. }
procedure LoadExistingSettings();
var
  Path, Text: String;
  S, L: Integer;
begin
  if LoadedFor = ExpandConstant('{app}') then Exit;
  LoadedFor := ExpandConstant('{app}');
  Path := SourceConfigPath();
  if Path = '' then Exit;
  Text := LoadText(Path);
  if FindJsonString(Text, 'DefaultConnection', S, L) then
    ParseConnection(JsonUnescape(Copy(Text, S, L)));
  if FindJsonString(Text, 'Urls', S, L) and (UrlPort(Copy(Text, S, L)) <> '') then
    PortPage.Values[1] := UrlPort(Copy(Text, S, L));
  Log('Pre-filled settings from ' + Path);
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
    'Enter the MySQL connection details. When updating, the current settings are filled in. ' +
    'They are saved to ' + ConfigName + ' in the install folder.');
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
  Result := Result + NewLine + NewLine + 'Database:' + NewLine +
    Space + 'Server: ' + Trim(DbPage.Values[0]) + ':' + Trim(PortPage.Values[0]) + NewLine +
    Space + 'Database: ' + Trim(DbPage.Values[1]) + NewLine +
    Space + 'User: ' + Trim(DbPage.Values[2]) + NewLine +
    NewLine + 'API port:' + NewLine + Space + Trim(PortPage.Values[1]);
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

{ Writes the wizard's values into the settings file, keeping anything else already in it. }
procedure WriteSettings();
var
  Text: String;
begin
  if FileExists(ConfigPath()) then
    Text := LoadText(ConfigPath())
  else
    Text := '{' + #13#10 + '}';
  Text := SetJsonString(Text, 'Urls', 'http://0.0.0.0:' + Trim(PortPage.Values[1]));
  Text := SetJsonString(Text, 'DefaultConnection', BuildConnection());
  SaveText(ConfigPath(), Text);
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
    { A silent update keeps the existing settings as they are. }
    if not (WizardSilent() and FileExists(ConfigPath())) then WriteSettings();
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
  if CurPageID = DbPage.ID then LoadExistingSettings();
  if (CurPageID = wpFinished) and ServiceStarted then
    WizardForm.FinishedLabel.Caption :=
      'The {#AppName} service ({#AppVersion}) is installed and running. It starts automatically with Windows.' + #13#10#13#10 +
      'Settings: ' + ConfigPath() + #13#10#13#10 +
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
