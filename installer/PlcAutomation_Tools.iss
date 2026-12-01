; Installer für PlcAutomation Tools (REST-API + TIA-MCP + PlcSim-MCP) ab 1.5.1.
; Wird von scripts\Build-Installer.ps1 gebaut. StageDir: TiaREST\runtimes\v20|v21, TiaMCP, PlcSimMCP.
; Wizard: Mehrfachauswahl TIA-Versionen, Einfachauswahl PLCSIM-Advanced-API;
; schreibt MCP RestInstances und je Runtime appsettings.json (inkl. PlcSimApiVersion).
; Default-Ports: MCP 6280, REST V20 6281, REST V21 6282.
; Silent: /GIT=1 /PYTHON=1 /VSCODE=1 /PLCSIMVERSION=8.0|auto|off

#ifndef AppVersion
  #define AppVersion "1.5.1"
#endif
#ifndef StageDir
  #define StageDir "stage"
#endif
#if !Defined(DefaultMcpPort) || !Defined(DefaultPlcSimMcpPort) || !Defined(DefaultRestPortV20) || !Defined(DefaultRestPortV21) || !Defined(DefaultSiemensPath)
  #error Default values missing: build the installer with scripts\Build-Installer.ps1
#endif
#define RestExe "PlcAutomation_Tool_TiaREST.exe"
#define McpExe "PlcAutomation_Tool_TiaMCP.exe"
#define PlcSimMcpExe "PlcAutomation_Tool_PlcSimMCP.exe"

[Setup]
AppId={{90272404-1F55-4F0B-8022-FFF6AA5E0627}
AppName=PlcAutomation Tools
AppVersion={#AppVersion}
AppPublisher=Tophinke
DefaultDirName={autopf}\PlcAutomation_Tools
DefaultGroupName=PlcAutomation Tools
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=PlcAutomation_Tools_Setup_{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\TiaMCP\{#McpExe}
CloseApplications=yes

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

; Zusätzliche Tools: Git / Python / VS Code. Silent: /GIT=1 /PYTHON=1 /VSCODE=1
; PLCSIM Advanced API: /PLCSIMVERSION=8.0 (oder auto / off)
[Tasks]
Name: "autostart"; Description: "{cm:TaskAutostart}"; Flags: unchecked

[CustomMessages]
; --- German ---
german.TaskAutostart=MCP-Server (TIA und PLCSIM) bei der Anmeldung automatisch starten
german.PlcSimPageCaption=PLCSIM Advanced
german.PlcSimPageDescription=API-Version der Simulations-Runtime
german.PlcSimPageInfo=Die REST-API lädt genau eine PLCSIM-Advanced-API. Installiert unter Common Files\Siemens\PLCSIMADV\API. Nach einem Wechsel REST-Prozess neu starten.
german.PlcSimAuto=Automatisch (höchste installierte Version)
german.PlcSimOff=PLCSIM Advanced nicht verwenden
german.PlcSimItem=PLCSIM Advanced API %1
german.PlcSimNoneFound=Keine PLCSIM-Advanced-API gefunden. „Automatisch“ wählt später die höchste Version, sobald eine API installiert ist.
german.PlcSimReady=PLCSIM-API:
german.DepsPageCaption=Zusätzliche Tools
german.DepsPageDescription=Git, Python und VS Code für den TIA-PLC-Workspace-Skill
german.DepsPageInfo=Der MCP-Skill „tia-plc-workspace“ (Projekt abbilden / Sync / Merge) braucht auf diesem Rechner zusätzlich:
german.DepsGitTitle=Git über winget installieren
german.DepsGitBody=Sync: lokale Dateiänderungen erkennen (Tag „tia/last-export“, git status / diff). Paket Git.Git → PATH.
german.DepsPythonTitle=Python über winget installieren
german.DepsPythonBody=Skill-Hilfsskripte (update_catalog, compare_sync, merge_element, …). Paket Python.PythonInstallManager + aktuelle Runtime („py install default“).
german.DepsVsCodeTitle=VS Code über winget installieren
german.DepsVsCodeBody=3-Wege-Merge bei Sync-Konflikten (Choice Merge): code --merge. OpenCode hat keinen Merge-Editor. Paket Microsoft.VisualStudioCode → PATH („code“).
german.DepsNote=Bereits vorhandene Programme bleiben unverändert (Vorab-Prüfung). Nach Installation ggf. neues Terminal für PATH. Ohne winget: Optionen deaktiviert. Silent: /GIT=1 /PYTHON=1 /VSCODE=1.
german.DepsGitAlready=bereits verfügbar — Installation nicht nötig
german.DepsPythonAlready=bereits verfügbar — Installation nicht nötig
german.DepsVsCodeAlready=bereits verfügbar — Installation nicht nötig
german.DepsWingetMissing=winget wurde nicht gefunden. Git/Python/VS Code bitte manuell installieren oder den App Installer (Microsoft Store) aktualisieren.
german.DepsInstallingGit=Git wird über winget installiert …
german.DepsInstallingPython=Python Install Manager wird über winget installiert …
german.DepsInstallingPythonRuntime=Aktuelle Python-Runtime wird installiert (py install default) …
german.DepsInstallingVsCode=VS Code wird über winget installiert …
german.DepsGitFailed=Git-Installation über winget ist fehlgeschlagen (Exit-Code %1). Manuell: winget install -e --id Git.Git
german.DepsPythonFailed=Python-Installation über winget ist fehlgeschlagen (Exit-Code %1). Manuell: winget install -e --id Python.PythonInstallManager
german.DepsPythonRuntimeFailed=Python-Runtime (py install default) ist fehlgeschlagen (Exit-Code %1). Manuell: py install default
german.DepsVsCodeFailed=VS-Code-Installation über winget ist fehlgeschlagen (Exit-Code %1). Manuell: winget install -e --id Microsoft.VisualStudioCode
; --- English ---
english.TaskAutostart=Start the MCP servers (TIA and PLCSIM) automatically at logon
english.PlcSimPageCaption=PLCSIM Advanced
english.PlcSimPageDescription=Simulation Runtime API version
english.PlcSimPageInfo=The REST API loads exactly one PLCSIM Advanced API. Installed under Common Files\Siemens\PLCSIMADV\API. Restart the REST process after changing the version.
english.PlcSimAuto=Automatic (highest installed version)
english.PlcSimOff=Do not use PLCSIM Advanced
english.PlcSimItem=PLCSIM Advanced API %1
english.PlcSimNoneFound=No PLCSIM Advanced API found. “Automatic” will pick the highest version once an API is installed.
english.PlcSimReady=PLCSIM API:
english.DepsPageCaption=Additional tools
english.DepsPageDescription=Git, Python, and VS Code for the TIA PLC workspace skill
english.DepsPageInfo=The MCP skill “tia-plc-workspace” (project mirror / sync / merge) also needs on this machine:
english.DepsGitTitle=Install Git via winget
english.DepsGitBody=Sync: detect local file changes (tag “tia/last-export”, git status / diff). Package Git.Git → PATH.
english.DepsPythonTitle=Install Python via winget
english.DepsPythonBody=Skill helper scripts (update_catalog, compare_sync, merge_element, …). Package Python.PythonInstallManager + current runtime (“py install default”).
english.DepsVsCodeTitle=Install VS Code via winget
english.DepsVsCodeBody=3-way merge on sync conflicts (choice Merge): code --merge. OpenCode has no merge editor. Package Microsoft.VisualStudioCode → PATH (“code”).
english.DepsNote=Already installed programs are left unchanged (pre-check). After install, open a new terminal for PATH. Without winget: options disabled. Silent: /GIT=1 /PYTHON=1 /VSCODE=1.
english.DepsGitAlready=already available — install not needed
english.DepsPythonAlready=already available — install not needed
english.DepsVsCodeAlready=already available — install not needed
english.DepsWingetMissing=winget was not found. Install Git/Python/VS Code manually or update App Installer (Microsoft Store).
english.DepsInstallingGit=Installing Git via winget …
english.DepsInstallingPython=Installing Python Install Manager via winget …
english.DepsInstallingPythonRuntime=Installing current Python runtime (py install default) …
english.DepsInstallingVsCode=Installing VS Code via winget …
english.DepsGitFailed=Git install via winget failed (exit code %1). Manual: winget install -e --id Git.Git
english.DepsPythonFailed=Python install via winget failed (exit code %1). Manual: winget install -e --id Python.PythonInstallManager
english.DepsPythonRuntimeFailed=Python runtime (py install default) failed (exit code %1). Manual: py install default
english.DepsVsCodeFailed=VS Code install via winget failed (exit code %1). Manual: winget install -e --id Microsoft.VisualStudioCode

[Files]
Source: "{#StageDir}\TiaREST\*"; DestDir: "{app}\TiaREST"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\TiaMCP\*"; DestDir: "{app}\TiaMCP"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#StageDir}\PlcSimMCP\*"; DestDir: "{app}\PlcSimMCP"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\PlcAutomation Tools\PlcAutomation MCP-Server"; Filename: "{app}\TiaMCP\{#McpExe}"; WorkingDir: "{app}\TiaMCP"
Name: "{autoprograms}\PlcAutomation Tools\PlcAutomation PlcSim-MCP"; Filename: "{app}\PlcSimMCP\{#PlcSimMcpExe}"; WorkingDir: "{app}\PlcSimMCP"
Name: "{autostartup}\PlcAutomation MCP-Server"; Filename: "{app}\TiaMCP\{#McpExe}"; WorkingDir: "{app}\TiaMCP"; Tasks: autostart
Name: "{autostartup}\PlcAutomation PlcSim-MCP"; Filename: "{app}\PlcSimMCP\{#PlcSimMcpExe}"; WorkingDir: "{app}\PlcSimMCP"; Tasks: autostart

[Run]
Filename: "{app}\TiaMCP\{#McpExe}"; WorkingDir: "{app}\TiaMCP"; Description: "TIA-MCP-Server jetzt starten"; Flags: nowait postinstall skipifsilent unchecked runasoriginaluser
Filename: "{app}\PlcSimMCP\{#PlcSimMcpExe}"; WorkingDir: "{app}\PlcSimMCP"; Description: "PlcSim-MCP-Server jetzt starten"; Flags: nowait postinstall skipifsilent unchecked runasoriginaluser

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/F /IM {#McpExe}"; Flags: runhidden; RunOnceId: "StopMcp"
Filename: "taskkill.exe"; Parameters: "/F /IM {#PlcSimMcpExe}"; Flags: runhidden; RunOnceId: "StopPlcSimMcp"
Filename: "taskkill.exe"; Parameters: "/F /IM {#RestExe}"; Flags: runhidden; RunOnceId: "StopRest"

[Code]
type
  TGuidData = record
    A, B, C, D: LongWord;
  end;

function CoCreateGuid(var Guid: TGuidData): Integer; external 'CoCreateGuid@ole32.dll stdcall';

const
  WM_SETTINGCHANGE = $001A;
  SMTO_ABORTIFHUNG = $0002;

function SendMessageTimeout(Wnd: HWND; Msg, wParam: LongWord; lParam: String;
  Flags, Timeout: LongWord; var dwResult: DWORD): DWORD;
  external 'SendMessageTimeoutW@user32.dll stdcall';

var
  ConfigPage: TInputQueryWizardPage;
  SiemensPage: TInputDirWizardPage;
  VersionPage: TInputOptionWizardPage;
  PlcSimPage: TInputOptionWizardPage;
  DepsPage: TWizardPage;
  DepsGitCheck: TNewCheckBox;
  DepsPythonCheck: TNewCheckBox;
  DepsVsCodeCheck: TNewCheckBox;
  DepsInfoLabel: TNewStaticText;
  DepsGitBodyLabel: TNewStaticText;
  DepsPythonBodyLabel: TNewStaticText;
  DepsVsCodeBodyLabel: TNewStaticText;
  DepsNoteLabel: TNewStaticText;
  Versions: TStringList;
  PreferredVersions: TStringList;
  PreferredVersion: String;
  PlcSimVersions: TStringList;
  PreferredPlcSimVersion: String;
  PreferredPlcSimEnabled: Boolean;
  GitAlreadyInstalled: Boolean;
  PythonAlreadyInstalled: Boolean;
  VsCodeAlreadyInstalled: Boolean;
  WingetAvailableFlag: Boolean;

{ API-Key aus zwei zufälligen GUIDs (Windows-Kryptozufall), 64 Hex-Zeichen }
function NewApiKey(): String;
var
  Guid: TGuidData;
  I: Integer;
begin
  Result := '';
  for I := 1 to 2 do begin
    if CoCreateGuid(Guid) <> 0 then
      RaiseException('CoCreateGuid failed');
    Result := Result + Format('%.8x%.8x%.8x%.8x', [Guid.A, Guid.B, Guid.C, Guid.D]);
  end;
  Result := Lowercase(Result);
end;

{ --- Minimaler JSON-Zugriff auf "Key": Wert; die Schlüssel sind in den appsettings.json eindeutig. --- }

function JsonFindValue(const S, Key: String; var ValueStart, ValueEnd: Integer; var Quoted: Boolean): Boolean;
var
  P, I, L: Integer;
begin
  Result := False;
  P := Pos('"' + Key + '"', S);
  if P = 0 then
    Exit;
  L := Length(S);
  I := P + Length(Key) + 2;
  while (I <= L) and (S[I] <> ':') do
    I := I + 1;
  I := I + 1;
  while (I <= L) and ((S[I] = ' ') or (S[I] = #9)) do
    I := I + 1;
  if I > L then
    Exit;
  Quoted := S[I] = '"';
  if Quoted then begin
    I := I + 1;
    ValueStart := I;
    while (I <= L) and (S[I] <> '"') do begin
      if S[I] = '\' then
        I := I + 1;
      I := I + 1;
    end;
    if I > L then
      Exit;
    ValueEnd := I;
  end else begin
    ValueStart := I;
    while (I <= L) and (S[I] <> ',') and (S[I] <> '}') and (S[I] <> #13) and (S[I] <> #10) do
      I := I + 1;
    ValueEnd := I;
    while (ValueEnd > ValueStart) and ((S[ValueEnd - 1] = ' ') or (S[ValueEnd - 1] = #9)) do
      ValueEnd := ValueEnd - 1;
  end;
  Result := True;
end;

{ Nicht-ASCII-Zeichen werden als \uXXXX geschrieben, damit die Datei unabhängig von der Codepage gültiges UTF-8 bleibt. }
function JsonEscape(const Value: String): String;
var
  I: Integer;
  C: Char;
begin
  Result := '';
  for I := 1 to Length(Value) do begin
    C := Value[I];
    if (C = '\') or (C = '"') then
      Result := Result + '\' + C
    else if (Ord(C) < 32) or (Ord(C) > 126) then
      Result := Result + '\u' + Format('%.4x', [Ord(C)])
    else
      Result := Result + C;
  end;
end;

function JsonUnescape(const Value: String): String;
var
  I: Integer;
begin
  Result := '';
  I := 1;
  while I <= Length(Value) do begin
    if (Value[I] = '\') and (I < Length(Value)) then begin
      I := I + 1;
      if (Value[I] = 'u') and (I + 4 <= Length(Value)) then begin
        Result := Result + Chr(StrToInt('$' + Copy(Value, I + 1, 4)));
        I := I + 4;
      end else
        Result := Result + Value[I];
    end else
      Result := Result + Value[I];
    I := I + 1;
  end;
end;

function LoadJson(const FileName: String; var S: String): Boolean;
var
  Raw: AnsiString;
begin
  Result := LoadStringFromFile(FileName, Raw);
  if Result then
    S := String(Raw);
end;

function ReadJsonSetting(const FileName, Key, Default: String): String;
var
  S: String;
  ValueStart, ValueEnd: Integer;
  Quoted: Boolean;
begin
  Result := Default;
  if LoadJson(FileName, S) and JsonFindValue(S, Key, ValueStart, ValueEnd, Quoted) then begin
    if Quoted then
      Result := JsonUnescape(Copy(S, ValueStart, ValueEnd - ValueStart))
    else
      Result := Copy(S, ValueStart, ValueEnd - ValueStart);
  end;
end;

{ Ersetzt den Wert; ein Wert in Anführungszeichen bleibt ein String, sonst wird er unverändert (Zahl) geschrieben. }
procedure SetJsonValue(var S: String; const FileName, Key, Value: String);
var
  ValueStart, ValueEnd: Integer;
  Quoted: Boolean;
  NewValue: String;
begin
  if not JsonFindValue(S, Key, ValueStart, ValueEnd, Quoted) then
    RaiseException('Setting ' + Key + ' not found in ' + FileName);
  if Quoted then
    NewValue := JsonEscape(Value)
  else
    NewValue := Value;
  S := Copy(S, 1, ValueStart - 1) + NewValue + Copy(S, ValueEnd, Length(S));
end;

procedure SaveJson(const FileName, S: String);
begin
  if not SaveStringToFile(FileName, AnsiString(S), False) then
    RaiseException('Cannot write ' + FileName);
end;

{ --- TIA-Portal-Openness-Versionen ---
  Klassisch (≤V20): Portal V*\PublicAPI\V<api>\Siemens.Engineering.dll
  Modular (V21+):   Portal V*\PublicAPI\V<api>\net*\Siemens.Engineering.Base.dll
  Es werden alle PublicAPI-Versionen unter allen Portal-V*-Ordnern angeboten. --- }

function HasOpennessApi(const ApiRoot: String): Boolean;
var
  NetFind: TFindRec;
begin
  Result := FileExists(AddBackslash(ApiRoot) + 'Siemens.Engineering.dll')
    or FileExists(AddBackslash(ApiRoot) + 'Siemens.Engineering.Base.dll');
  if Result then
    Exit;
  if FindFirst(AddBackslash(ApiRoot) + 'net*', NetFind) then begin
    try
      repeat
        if (NetFind.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then begin
          if FileExists(AddBackslash(ApiRoot) + NetFind.Name + '\Siemens.Engineering.dll')
            or FileExists(AddBackslash(ApiRoot) + NetFind.Name + '\Siemens.Engineering.Base.dll') then begin
            Result := True;
            Exit;
          end;
        end;
      until not FindNext(NetFind);
    finally
      FindClose(NetFind);
    end;
  end;
end;

procedure FindVersions(const BasePath: String; List: TStringList);
var
  PortalFind, ApiFind: TFindRec;
  PortalPath, ApiRoot, Version: String;
begin
  List.Clear;
  if FindFirst(AddBackslash(BasePath) + 'Portal V*', PortalFind) then begin
    try
      repeat
        if (PortalFind.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then begin
          PortalPath := AddBackslash(BasePath) + PortalFind.Name;
          if FindFirst(AddBackslash(PortalPath) + 'PublicAPI\V*', ApiFind) then begin
            try
              repeat
                if (ApiFind.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then begin
                  { V20.AddIn u. Ä. überspringen }
                  if Pos('.', ApiFind.Name) = 0 then begin
                    Version := Copy(ApiFind.Name, 2, Length(ApiFind.Name));
                    ApiRoot := AddBackslash(PortalPath) + 'PublicAPI\' + ApiFind.Name;
                    if HasOpennessApi(ApiRoot) and (List.IndexOf(Version) < 0) then
                      List.Add(Version);
                  end;
                end;
              until not FindNext(ApiFind);
            finally
              FindClose(ApiFind);
            end;
          end;
        end;
      until not FindNext(PortalFind);
    finally
      FindClose(PortalFind);
    end;
  end;
  List.Sort;
end;

function SelectedVersion(): String;
begin
  if Assigned(PreferredVersions) and (PreferredVersions.Count > 0) then
    Result := PreferredVersions[PreferredVersions.Count - 1]
  else if Versions.Count > 0 then
    Result := Versions[Versions.Count - 1]
  else
    Result := PreferredVersion;
end;

{ Runtime family for shipped binaries: V20 (API 17–20) or V21. }
function RuntimeFolderForVersion(const Ver: String): String;
var
  Major: Integer;
begin
  Major := StrToIntDef(Ver, 0);
  if Major >= 21 then
    Result := 'v21'
  else
    Result := 'v20';
end;

function DefaultRestPortForVersion(const Ver: String): String;
var
  Major: Integer;
begin
  Major := StrToIntDef(Ver, 0);
  if Major >= 21 then
    Result := '{#DefaultRestPortV21}'
  else
    Result := '{#DefaultRestPortV20}';
end;

{ One TiaVersion per shipped runtime folder (highest selected wins). }
procedure CollapseToRuntimes(Selected: TStringList; OutList: TStringList);
var
  I, Major, Best20, Best21: Integer;
  V: String;
begin
  OutList.Clear;
  Best20 := -1;
  Best21 := -1;
  for I := 0 to Selected.Count - 1 do begin
    V := Selected[I];
    Major := StrToIntDef(V, 0);
    if Major >= 21 then begin
      if Major > Best21 then
        Best21 := Major;
    end else if Major >= 17 then begin
      if Major > Best20 then
        Best20 := Major;
    end;
  end;
  if Best20 >= 0 then
    OutList.Add(IntToStr(Best20));
  if Best21 >= 0 then
    OutList.Add(IntToStr(Best21));
end;

function CollectSelectedVersions(Target: TStringList): Boolean;
var
  I: Integer;
  Raw: TStringList;
begin
  Target.Clear;
  Raw := TStringList.Create;
  try
    for I := 0 to Versions.Count - 1 do
      if VersionPage.Values[I] then
        Raw.Add(Versions[I]);
    CollapseToRuntimes(Raw, Target);
    Result := Target.Count > 0;
  finally
    Raw.Free;
  end;
end;

procedure SetJsonArrayValue(var S: String; const FileName, Key, ArrayJson: String);
var
  KeyPos, BracketStart, BracketEnd, Depth, I: Integer;
begin
  KeyPos := Pos('"' + Key + '"', S);
  if KeyPos = 0 then
    RaiseException('Setting ' + Key + ' not found in ' + FileName);
  BracketStart := 0;
  for I := KeyPos to Length(S) do
    if S[I] = '[' then begin
      BracketStart := I;
      Break;
    end;
  if BracketStart = 0 then
    RaiseException('Array start for ' + Key + ' not found in ' + FileName);
  Depth := 0;
  BracketEnd := 0;
  for I := BracketStart to Length(S) do begin
    if S[I] = '[' then
      Depth := Depth + 1
    else if S[I] = ']' then begin
      Depth := Depth - 1;
      if Depth = 0 then begin
        BracketEnd := I;
        Break;
      end;
    end;
  end;
  if BracketEnd = 0 then
    RaiseException('Array end for ' + Key + ' not found in ' + FileName);
  S := Copy(S, 1, BracketStart - 1) + ArrayJson + Copy(S, BracketEnd + 1, Length(S));
end;

function SelectedVersionsSummary(): String;
var
  I: Integer;
begin
  Result := '';
  if not Assigned(PreferredVersions) then
    Exit;
  for I := 0 to PreferredVersions.Count - 1 do begin
    if Result <> '' then
      Result := Result + ', ';
    Result := Result + 'V' + PreferredVersions[I] + ' (REST :' + DefaultRestPortForVersion(PreferredVersions[I]) + ')';
  end;
end;

function IsValidPort(const Value: String): Boolean;
var
  Port: Integer;
begin
  Port := StrToIntDef(Trim(Value), 0);
  Result := (Port >= 1) and (Port <= 65535) and (IntToStr(Port) = Trim(Value));
end;

function PortsConflict(const McpPort: String; Selected: TStringList): Boolean;
var
  I, J: Integer;
  Ports: TStringList;
begin
  Result := False;
  Ports := TStringList.Create;
  try
    Ports.Add(Trim(McpPort));
    Ports.Add('{#DefaultPlcSimMcpPort}');
    for I := 0 to Selected.Count - 1 do
      Ports.Add(DefaultRestPortForVersion(Selected[I]));
    for I := 0 to Ports.Count - 1 do
      for J := I + 1 to Ports.Count - 1 do
        if Ports[I] = Ports[J] then begin
          Result := True;
          Exit;
        end;
  finally
    Ports.Free;
  end;
end;

{ --- PLCSIM Advanced API (eine Version, Standardpfad Common Files) --- }

function ParseVerPart(const S: String; Index: Integer): Integer;
var
  P: Integer;
begin
  P := Pos('.', S);
  if P = 0 then begin
    if Index = 0 then
      Result := StrToIntDef(S, 0)
    else
      Result := 0;
  end else if Index = 0 then
    Result := StrToIntDef(Copy(S, 1, P - 1), 0)
  else
    Result := StrToIntDef(Copy(S, P + 1, Length(S)), 0);
end;

procedure SortVersionList(List: TStringList);
var
  I: Integer;
  Swapped: Boolean;
  Tmp: String;
begin
  if List.Count < 2 then
    Exit;
  repeat
    Swapped := False;
    for I := 0 to List.Count - 2 do begin
      if (ParseVerPart(List[I], 0) > ParseVerPart(List[I + 1], 0)) or
         ((ParseVerPart(List[I], 0) = ParseVerPart(List[I + 1], 0)) and
          (ParseVerPart(List[I], 1) > ParseVerPart(List[I + 1], 1))) then begin
        Tmp := List[I];
        List[I] := List[I + 1];
        List[I + 1] := Tmp;
        Swapped := True;
      end;
    end;
  until not Swapped;
end;

procedure AddPlcSimVersionsFromRoot(const Root: String; List: TStringList);
var
  FindRec: TFindRec;
  Ver, Folder: String;
begin
  if not DirExists(Root) then
    Exit;
  if FindFirst(AddBackslash(Root) + '*', FindRec) then begin
    try
      repeat
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then begin
          if (FindRec.Name <> '.') and (FindRec.Name <> '..') then begin
            Ver := FindRec.Name;
            Folder := AddBackslash(Root) + Ver;
            if (FileExists(Folder + '\Siemens.Simatic.Simulation.Runtime.Api.x64.dll') or
                FileExists(Folder + '\Siemens.Simatic.Simulation.Runtime.Api.x86.dll')) and
               (List.IndexOf(Ver) < 0) then
              List.Add(Ver);
          end;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

procedure FindPlcSimVersions(List: TStringList);
begin
  List.Clear;
  AddPlcSimVersionsFromRoot(ExpandConstant('{commonpf32}\Siemens\PLCSIMADV\API'), List);
  AddPlcSimVersionsFromRoot(ExpandConstant('{commonpf}\Siemens\PLCSIMADV\API'), List);
  SortVersionList(List);
end;

procedure ApplyPlcSimSelection(const Choice: String);
var
  Value: String;
begin
  Value := Lowercase(Trim(Choice));
  if (Value = 'off') or (Value = 'none') or (Value = 'disabled') then begin
    PreferredPlcSimEnabled := False;
    PreferredPlcSimVersion := 'auto';
  end else begin
    PreferredPlcSimEnabled := True;
    if (Value = '') or (Value = 'auto') or (Value = 'highest') then
      PreferredPlcSimVersion := 'auto'
    else
      PreferredPlcSimVersion := Trim(Choice);
  end;
end;

function SelectedPlcSimChoice(): String;
var
  I: Integer;
begin
  Result := 'auto';
  if not Assigned(PlcSimPage) then
    Exit;
  if PlcSimPage.Values[0] then begin
    Result := 'auto';
    Exit;
  end;
  if Assigned(PlcSimVersions) then begin
    for I := 0 to PlcSimVersions.Count - 1 do
      if PlcSimPage.Values[I + 1] then begin
        Result := PlcSimVersions[I];
        Exit;
      end;
    if PlcSimPage.Values[PlcSimVersions.Count + 1] then
      Result := 'off';
  end;
end;

function PlcSimReadyText(): String;
begin
  if not PreferredPlcSimEnabled then
    Result := ExpandConstant('{cm:PlcSimOff}')
  else if PreferredPlcSimVersion = 'auto' then
    Result := ExpandConstant('{cm:PlcSimAuto}')
  else
    Result := 'API ' + PreferredPlcSimVersion;
end;

procedure SelectPlcSimRadio();
var
  I, Idx: Integer;
begin
  if not Assigned(PlcSimPage) then
    Exit;
  for I := 0 to PlcSimPage.CheckListBox.Items.Count - 1 do
    PlcSimPage.Values[I] := False;
  if not PreferredPlcSimEnabled then
    Idx := PlcSimVersions.Count + 1
  else if (PreferredPlcSimVersion = 'auto') or (PreferredPlcSimVersion = '') then
    Idx := 0
  else begin
    Idx := PlcSimVersions.IndexOf(PreferredPlcSimVersion);
    if Idx >= 0 then
      Idx := Idx + 1
    else if PlcSimVersions.Count > 0 then
      Idx := PlcSimVersions.Count
    else
      Idx := 0;
  end;
  if (Idx >= 0) and (Idx < PlcSimPage.CheckListBox.Items.Count) then
    PlcSimPage.Values[Idx] := True;
end;

procedure CreatePlcSimPage();
var
  I: Integer;
  ParamVer, PrevEnabled, RestFile: String;
begin
  PlcSimVersions := TStringList.Create;
  FindPlcSimVersions(PlcSimVersions);

  PreferredPlcSimEnabled := True;
  PreferredPlcSimVersion := 'auto';
  if PlcSimVersions.Count > 0 then
    PreferredPlcSimVersion := PlcSimVersions[PlcSimVersions.Count - 1];

  if WizardForm.PrevAppDir <> '' then begin
    RestFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaREST\runtimes\v21\appsettings.json';
    if not FileExists(RestFile) then
      RestFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaREST\runtimes\v20\appsettings.json';
    if not FileExists(RestFile) then
      RestFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaREST\appsettings.json';
    if FileExists(RestFile) then begin
      PrevEnabled := ReadJsonSetting(RestFile, 'PlcSimEnabled', 'true');
      PreferredPlcSimVersion := ReadJsonSetting(RestFile, 'PlcSimApiVersion', PreferredPlcSimVersion);
      if (Lowercase(PrevEnabled) = 'false') or (PrevEnabled = '0') then
        PreferredPlcSimEnabled := False;
    end;
  end;

  ParamVer := ExpandConstant('{param:PLCSIMVERSION|}');
  if ParamVer <> '' then
    ApplyPlcSimSelection(ParamVer);

  PlcSimPage := CreateInputOptionPage(VersionPage.ID,
    ExpandConstant('{cm:PlcSimPageCaption}'),
    ExpandConstant('{cm:PlcSimPageDescription}'),
    ExpandConstant('{cm:PlcSimPageInfo}'), True, False);
  PlcSimPage.Add(ExpandConstant('{cm:PlcSimAuto}'));
  for I := 0 to PlcSimVersions.Count - 1 do
    PlcSimPage.Add(FmtMessage(ExpandConstant('{cm:PlcSimItem}'), [PlcSimVersions[I]]));
  PlcSimPage.Add(ExpandConstant('{cm:PlcSimOff}'));
  if PlcSimVersions.Count = 0 then
    PlcSimPage.SubCaptionLabel.Caption := ExpandConstant('{cm:PlcSimNoneFound}');
  SelectPlcSimRadio();
end;

{ --- Git / Python / winget --- }

function CommandSucceeds(const Exe, Params: String): Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(Exe, Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

function DetectWinget(): Boolean;
begin
  { App Installer legt winget oft unter LocalAppData ab; PATH der Setup-Session kann veraltet sein. }
  Result := FileExists(ExpandConstant('{localappdata}\Microsoft\WindowsApps\winget.exe'))
    or CommandSucceeds('winget', '--version')
    or CommandSucceeds(ExpandConstant('{cmd}'), '/C winget --version >nul 2>&1');
end;

function CmdLineFlag(const Name: String): Boolean;
begin
  Result := ExpandConstant('{param:' + Name + '|0}') = '1';
end;

function DetectGit(): Boolean;
begin
  Result := CommandSucceeds('git', '--version')
    or FileExists(ExpandConstant('{pf}\Git\cmd\git.exe'))
    or FileExists(ExpandConstant('{pf32}\Git\cmd\git.exe'));
end;

function DetectPython(): Boolean;
begin
  { Nutzbare Runtime — nicht nur der Install Manager ohne Interpreter. }
  Result := CommandSucceeds('python', '--version')
    or CommandSucceeds('py', '-3 --version')
    or CommandSucceeds('py', '--version')
    or DirExists(ExpandConstant('{localappdata}\Programs\Python'));
end;

function DetectVsCode(): Boolean;
begin
  Result := CommandSucceeds('code', '--version')
    or FileExists(ExpandConstant('{localappdata}\Programs\Microsoft VS Code\Code.exe'))
    or FileExists(ExpandConstant('{pf}\Microsoft VS Code\Code.exe'))
    or FileExists(ExpandConstant('{localappdata}\Programs\Microsoft VS Code\bin\code.cmd'))
    or FileExists(ExpandConstant('{pf}\Microsoft VS Code\bin\code.cmd'));
end;

function WingetExe(): String;
var
  Candidate: String;
begin
  Candidate := ExpandConstant('{localappdata}\Microsoft\WindowsApps\winget.exe');
  if FileExists(Candidate) then begin
    Result := Candidate;
    Exit;
  end;
  Result := 'winget';
end;

function InstallWithWinget(const PackageId, StatusMsg: String; var ResultCode: Integer): Boolean;
var
  Params: String;
begin
  WizardForm.StatusLabel.Caption := StatusMsg;
  WizardForm.StatusLabel.Update;
  { --scope machine: systemweiter PATH (Setup läuft als Admin). }
  Params := 'install --id ' + PackageId +
    ' -e --scope machine --accept-source-agreements --accept-package-agreements --disable-interactivity';
  Result := Exec(WingetExe(), Params, '', SW_SHOW, ewWaitUntilTerminated, ResultCode);
  if (not Result) or (ResultCode <> 0) then begin
    { Fallback ohne machine-scope (z. B. wenn Paket nur user-scope anbietet) }
    Params := 'install --id ' + PackageId +
      ' -e --accept-source-agreements --accept-package-agreements --disable-interactivity';
    Result := Exec(WingetExe(), Params, '', SW_SHOW, ewWaitUntilTerminated, ResultCode);
  end;
  Result := Result and (ResultCode = 0);
end;

procedure BroadcastPathChange();
var
  Dummy: DWORD;
begin
  { HWND_BROADCAST + WM_SETTINGCHANGE("Environment") — neue Prozesse sehen PATH. }
  SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, 0, 'Environment', SMTO_ABORTIFHUNG, 5000, Dummy);
end;

function InstallPythonRuntime(var ResultCode: Integer): Boolean;
begin
  WizardForm.StatusLabel.Caption := ExpandConstant('{cm:DepsInstallingPythonRuntime}');
  WizardForm.StatusLabel.Update;
  BroadcastPathChange();
  Result := Exec('py', 'install default', '', SW_SHOW, ewWaitUntilTerminated, ResultCode)
    and (ResultCode = 0);
  if not Result then
    Result := Exec('pymanager', 'install default', '', SW_SHOW, ewWaitUntilTerminated, ResultCode)
      and (ResultCode = 0);
  if not Result then
    Result := Exec(ExpandConstant('{cmd}'), '/C py install default', '', SW_SHOW, ewWaitUntilTerminated, ResultCode)
      and (ResultCode = 0);
end;

procedure CreateDepsPage(AfterID: Integer);
var
  TopPos: Integer;
begin
  DepsPage := CreateCustomPage(AfterID, ExpandConstant('{cm:DepsPageCaption}'),
    ExpandConstant('{cm:DepsPageDescription}'));

  DepsInfoLabel := TNewStaticText.Create(DepsPage);
  DepsInfoLabel.Parent := DepsPage.Surface;
  DepsInfoLabel.Left := ScaleX(0);
  DepsInfoLabel.Top := ScaleY(0);
  DepsInfoLabel.Width := DepsPage.SurfaceWidth;
  DepsInfoLabel.AutoSize := True;
  DepsInfoLabel.WordWrap := True;
  DepsInfoLabel.Caption := ExpandConstant('{cm:DepsPageInfo}');

  TopPos := DepsInfoLabel.Top + DepsInfoLabel.Height + ScaleY(12);

  DepsGitCheck := TNewCheckBox.Create(DepsPage);
  DepsGitCheck.Parent := DepsPage.Surface;
  DepsGitCheck.Left := ScaleX(0);
  DepsGitCheck.Top := TopPos;
  DepsGitCheck.Width := DepsPage.SurfaceWidth;
  DepsGitCheck.Caption := ExpandConstant('{cm:DepsGitTitle}');

  DepsGitBodyLabel := TNewStaticText.Create(DepsPage);
  DepsGitBodyLabel.Parent := DepsPage.Surface;
  DepsGitBodyLabel.Left := ScaleX(20);
  DepsGitBodyLabel.Top := DepsGitCheck.Top + DepsGitCheck.Height + ScaleY(2);
  DepsGitBodyLabel.Width := DepsPage.SurfaceWidth - ScaleX(20);
  DepsGitBodyLabel.AutoSize := True;
  DepsGitBodyLabel.WordWrap := True;
  DepsGitBodyLabel.Caption := ExpandConstant('{cm:DepsGitBody}');

  TopPos := DepsGitBodyLabel.Top + DepsGitBodyLabel.Height + ScaleY(14);

  DepsPythonCheck := TNewCheckBox.Create(DepsPage);
  DepsPythonCheck.Parent := DepsPage.Surface;
  DepsPythonCheck.Left := ScaleX(0);
  DepsPythonCheck.Top := TopPos;
  DepsPythonCheck.Width := DepsPage.SurfaceWidth;
  DepsPythonCheck.Caption := ExpandConstant('{cm:DepsPythonTitle}');

  DepsPythonBodyLabel := TNewStaticText.Create(DepsPage);
  DepsPythonBodyLabel.Parent := DepsPage.Surface;
  DepsPythonBodyLabel.Left := ScaleX(20);
  DepsPythonBodyLabel.Top := DepsPythonCheck.Top + DepsPythonCheck.Height + ScaleY(2);
  DepsPythonBodyLabel.Width := DepsPage.SurfaceWidth - ScaleX(20);
  DepsPythonBodyLabel.AutoSize := True;
  DepsPythonBodyLabel.WordWrap := True;
  DepsPythonBodyLabel.Caption := ExpandConstant('{cm:DepsPythonBody}');

  TopPos := DepsPythonBodyLabel.Top + DepsPythonBodyLabel.Height + ScaleY(10);

  DepsVsCodeCheck := TNewCheckBox.Create(DepsPage);
  DepsVsCodeCheck.Parent := DepsPage.Surface;
  DepsVsCodeCheck.Left := ScaleX(0);
  DepsVsCodeCheck.Top := TopPos;
  DepsVsCodeCheck.Width := DepsPage.SurfaceWidth;
  DepsVsCodeCheck.Caption := ExpandConstant('{cm:DepsVsCodeTitle}');

  DepsVsCodeBodyLabel := TNewStaticText.Create(DepsPage);
  DepsVsCodeBodyLabel.Parent := DepsPage.Surface;
  DepsVsCodeBodyLabel.Left := ScaleX(20);
  DepsVsCodeBodyLabel.Top := DepsVsCodeCheck.Top + DepsVsCodeCheck.Height + ScaleY(2);
  DepsVsCodeBodyLabel.Width := DepsPage.SurfaceWidth - ScaleX(20);
  DepsVsCodeBodyLabel.AutoSize := True;
  DepsVsCodeBodyLabel.WordWrap := True;
  DepsVsCodeBodyLabel.Caption := ExpandConstant('{cm:DepsVsCodeBody}');

  DepsNoteLabel := TNewStaticText.Create(DepsPage);
  DepsNoteLabel.Parent := DepsPage.Surface;
  DepsNoteLabel.Left := ScaleX(0);
  DepsNoteLabel.Top := DepsVsCodeBodyLabel.Top + DepsVsCodeBodyLabel.Height + ScaleY(10);
  DepsNoteLabel.Width := DepsPage.SurfaceWidth;
  DepsNoteLabel.AutoSize := True;
  DepsNoteLabel.WordWrap := True;
  DepsNoteLabel.Caption := ExpandConstant('{cm:DepsNote}');

  WingetAvailableFlag := DetectWinget();
  GitAlreadyInstalled := DetectGit();
  PythonAlreadyInstalled := DetectPython();
  VsCodeAlreadyInstalled := DetectVsCode();

  if not WingetAvailableFlag then begin
    DepsGitCheck.Enabled := False;
    DepsPythonCheck.Enabled := False;
    DepsVsCodeCheck.Enabled := False;
    DepsGitCheck.Checked := False;
    DepsPythonCheck.Checked := False;
    DepsVsCodeCheck.Checked := False;
    DepsNoteLabel.Caption := ExpandConstant('{cm:DepsWingetMissing}');
  end else begin
    if GitAlreadyInstalled then begin
      DepsGitCheck.Checked := False;
      DepsGitCheck.Enabled := False;
      DepsGitCheck.Caption := ExpandConstant('{cm:DepsGitTitle}') + ' — ' + ExpandConstant('{cm:DepsGitAlready}');
    end else if WizardSilent then
      DepsGitCheck.Checked := CmdLineFlag('GIT')
    else
      DepsGitCheck.Checked := True;

    if PythonAlreadyInstalled then begin
      DepsPythonCheck.Checked := False;
      DepsPythonCheck.Enabled := False;
      DepsPythonCheck.Caption := ExpandConstant('{cm:DepsPythonTitle}') + ' — ' + ExpandConstant('{cm:DepsPythonAlready}');
    end else if WizardSilent then
      DepsPythonCheck.Checked := CmdLineFlag('PYTHON')
    else
      DepsPythonCheck.Checked := True;

    if VsCodeAlreadyInstalled then begin
      DepsVsCodeCheck.Checked := False;
      DepsVsCodeCheck.Enabled := False;
      DepsVsCodeCheck.Caption := ExpandConstant('{cm:DepsVsCodeTitle}') + ' — ' + ExpandConstant('{cm:DepsVsCodeAlready}');
    end else if WizardSilent then
      DepsVsCodeCheck.Checked := CmdLineFlag('VSCODE')
    else
      DepsVsCodeCheck.Checked := True;
  end;
end;

{ --- Assistent --- }

procedure InitializeWizard();
var
  ApiKey, McpPort, SiemensPath, RestFile, McpFile: String;
begin
  Versions := TStringList.Create;
  PreferredVersions := TStringList.Create;

  ApiKey := NewApiKey();
  McpPort := '{#DefaultMcpPort}';
  SiemensPath := '{#DefaultSiemensPath}';
  PreferredVersion := '21';

  { Bei einer Aktualisierung die bisherige Konfiguration vorschlagen }
  if WizardForm.PrevAppDir <> '' then begin
    RestFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaREST\runtimes\v21\appsettings.json';
    if not FileExists(RestFile) then
      RestFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaREST\runtimes\v20\appsettings.json';
    if not FileExists(RestFile) then
      RestFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaREST\appsettings.json';
    McpFile := AddBackslash(WizardForm.PrevAppDir) + 'TiaMCP\appsettings.json';
    ApiKey := ReadJsonSetting(McpFile, 'ApiKey', ApiKey);
    McpPort := ReadJsonSetting(McpFile, 'Port', McpPort);
    SiemensPath := ReadJsonSetting(RestFile, 'SiemensPath', SiemensPath);
    PreferredVersion := ReadJsonSetting(RestFile, 'TiaVersion', PreferredVersion);
  end;

  ConfigPage := CreateInputQueryPage(wpSelectDir, 'Konfiguration', 'API-Key und MCP-Port',
    'Der API-Key schützt REST-API und MCP-Server. MCP-Clients (z. B. Cursor) senden ihn im Header X-API-Key. ' +
    'REST-Ports: V20 → {#DefaultRestPortV20}, V21 → {#DefaultRestPortV21} (pro gewählter Version eine Sidecar-Instanz).');
  ConfigPage.Add('API-Key:', False);
  ConfigPage.Add('Port des MCP-Servers (Default {#DefaultMcpPort}):', False);
  ConfigPage.Values[0] := ApiKey;
  ConfigPage.Values[1] := McpPort;

  SiemensPage := CreateInputDirPage(ConfigPage.ID, 'TIA Portal', 'Siemens-Installationsordner',
    'Ordner, in dem TIA Portal installiert ist. Er enthält je Version einen Unterordner "Portal V<Version>" mit der Openness-API (PublicAPI).',
    False, '');
  SiemensPage.Add('Siemens-Ordner:');
  SiemensPage.Values[0] := SiemensPath;

  VersionPage := CreateInputOptionPage(SiemensPage.ID, 'TIA Portal', 'TIA-Portal-Versionen',
    'Mehrfachauswahl: je Version startet MCP eine REST-Sidecar (V20-Familie :{#DefaultRestPortV20}, V21 :{#DefaultRestPortV21}).', False, False);

  CreatePlcSimPage();
  CreateDepsPage(PlcSimPage.ID);
end;

procedure DeinitializeSetup();
begin
  PreferredVersions.Free;
  Versions.Free;
  if Assigned(PlcSimVersions) then
    PlcSimVersions.Free;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  I: Integer;
  PreferMajor: Integer;
begin
  if CurPageID = VersionPage.ID then begin
    VersionPage.CheckListBox.Items.Clear;
    PreferMajor := StrToIntDef(PreferredVersion, 21);
    for I := 0 to Versions.Count - 1 do begin
      VersionPage.Add('TIA Portal V' + Versions[I] + '  → REST :' + DefaultRestPortForVersion(Versions[I]) +
        ' (' + RuntimeFolderForVersion(Versions[I]) + ')');
      { Vorauswahl: bevorzugte Version und höchste je Runtime-Familie }
      VersionPage.Values[I] := (Versions[I] = PreferredVersion) or
        (StrToIntDef(Versions[I], 0) = PreferMajor) or
        ((I = Versions.Count - 1) and (Versions.Count = 1));
    end;
    { Mindestens die höchste Version anhaken }
    if Versions.Count > 0 then
      VersionPage.Values[Versions.Count - 1] := True;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Selected: TStringList;
begin
  Result := True;
  if CurPageID = ConfigPage.ID then begin
    if Trim(ConfigPage.Values[0]) = '' then begin
      MsgBox('Bitte einen API-Key angeben.', mbError, MB_OK);
      Result := False;
    end else if not IsValidPort(ConfigPage.Values[1]) then begin
      MsgBox('Der MCP-Port muss eine Zahl zwischen 1 und 65535 sein.', mbError, MB_OK);
      Result := False;
    end;
  end else if CurPageID = SiemensPage.ID then begin
    FindVersions(SiemensPage.Values[0], Versions);
    if Versions.Count = 0 then begin
      MsgBox('In "' + SiemensPage.Values[0] + '" wurde keine TIA-Portal-Installation mit Openness-API gefunden ' +
        '(erwartet: Portal V*\PublicAPI\V*\Siemens.Engineering.dll oder …\V*\net48\Siemens.Engineering.Base.dll).', mbError, MB_OK);
      Result := False;
    end;
  end else if CurPageID = VersionPage.ID then begin
    Selected := TStringList.Create;
    try
      if not CollectSelectedVersions(Selected) then begin
        MsgBox('Bitte mindestens eine TIA-Portal-Version auswählen.', mbError, MB_OK);
        Result := False;
      end else if PortsConflict(ConfigPage.Values[1], Selected) then begin
        MsgBox('MCP-Port kollidiert mit einem REST-Default-Port. Bitte einen anderen MCP-Port wählen.', mbError, MB_OK);
        Result := False;
      end else begin
        PreferredVersions.Assign(Selected);
        PreferredVersion := Selected[Selected.Count - 1];
      end;
    finally
      Selected.Free;
    end;
  end else if CurPageID = PlcSimPage.ID then
    ApplyPlcSimSelection(SelectedPlcSimChoice());
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo + NewLine + NewLine +
    'Konfiguration:' + NewLine +
    Space + 'API-Key: ' + Trim(ConfigPage.Values[0]) + NewLine +
    Space + 'Port MCP-Server: ' + Trim(ConfigPage.Values[1]) + NewLine +
    Space + 'Port PlcSim-MCP: {#DefaultPlcSimMcpPort}' + NewLine +
    Space + 'Siemens-Ordner: ' + SiemensPage.Values[0] + NewLine +
    Space + 'TIA-Versionen: ' + SelectedVersionsSummary() + NewLine +
    Space + ExpandConstant('{cm:PlcSimReady}') + ' ' + PlcSimReadyText() + NewLine + NewLine +
    ExpandConstant('{cm:DepsPageCaption}') + ':' + NewLine +
    Space + 'Git (winget): ';
  if DepsGitCheck.Checked and DepsGitCheck.Enabled then
    Result := Result + 'ja'
  else if GitAlreadyInstalled then
    Result := Result + 'bereits vorhanden'
  else
    Result := Result + 'nein';
  Result := Result + NewLine + Space + 'Python (winget): ';
  if DepsPythonCheck.Checked and DepsPythonCheck.Enabled then
    Result := Result + 'ja'
  else if PythonAlreadyInstalled then
    Result := Result + 'bereits vorhanden'
  else
    Result := Result + 'nein';
  Result := Result + NewLine + Space + 'VS Code (winget): ';
  if DepsVsCodeCheck.Checked and DepsVsCodeCheck.Enabled then
    Result := Result + 'ja'
  else if VsCodeAlreadyInstalled then
    Result := Result + 'bereits vorhanden'
  else
    Result := Result + 'nein';
  if MemoTasksInfo <> '' then
    Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

function ShouldInstallGit(): Boolean;
begin
  Result := Assigned(DepsGitCheck) and DepsGitCheck.Checked and DepsGitCheck.Enabled and WingetAvailableFlag;
end;

function ShouldInstallPython(): Boolean;
begin
  Result := Assigned(DepsPythonCheck) and DepsPythonCheck.Checked and DepsPythonCheck.Enabled and WingetAvailableFlag;
end;

function ShouldInstallVsCode(): Boolean;
begin
  Result := Assigned(DepsVsCodeCheck) and DepsVsCodeCheck.Checked and DepsVsCodeCheck.Enabled and WingetAvailableFlag;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  FileName, S, ApiKey, McpPort, RestPort, Ver, Runtime, InstancesJson, SiemensPath: String;
  I: Integer;
  ResultCode: Integer;
  InstalledSomething: Boolean;
begin
  if CurStep <> ssPostInstall then
    Exit;

  ApiKey := Trim(ConfigPage.Values[0]);
  McpPort := Trim(ConfigPage.Values[1]);
  SiemensPath := SiemensPage.Values[0];
  if (not Assigned(PreferredVersions)) or (PreferredVersions.Count = 0) then begin
    PreferredVersions.Clear;
    PreferredVersions.Add(SelectedVersion());
  end;
  if Assigned(PlcSimPage) then
    ApplyPlcSimSelection(SelectedPlcSimChoice());

  InstancesJson := '[' + #13#10;
  for I := 0 to PreferredVersions.Count - 1 do begin
    Ver := PreferredVersions[I];
    RestPort := DefaultRestPortForVersion(Ver);
    Runtime := RuntimeFolderForVersion(Ver);
    FileName := ExpandConstant('{app}\TiaREST\runtimes\' + Runtime + '\appsettings.json');
    if not LoadJson(FileName, S) then
      RaiseException('Cannot read ' + FileName);
    SetJsonValue(S, FileName, 'ApiKey', ApiKey);
    SetJsonValue(S, FileName, 'Port', RestPort);
    SetJsonValue(S, FileName, 'TiaVersion', Ver);
    SetJsonValue(S, FileName, 'SiemensPath', SiemensPath);
    if PreferredPlcSimEnabled then
      SetJsonValue(S, FileName, 'PlcSimEnabled', 'true')
    else
      SetJsonValue(S, FileName, 'PlcSimEnabled', 'false');
    SetJsonValue(S, FileName, 'PlcSimApiVersion', PreferredPlcSimVersion);
    SaveJson(FileName, S);

    if I > 0 then
      InstancesJson := InstancesJson + ',' + #13#10;
    InstancesJson := InstancesJson +
      '      {' + #13#10 +
      '        "TiaVersion": "' + Ver + '",' + #13#10 +
      '        "Host": "localhost",' + #13#10 +
      '        "Port": ' + RestPort + #13#10 +
      '      }';
  end;
  InstancesJson := InstancesJson + #13#10 + '    ]';

  FileName := ExpandConstant('{app}\TiaMCP\appsettings.json');
  if not LoadJson(FileName, S) then
    RaiseException('Cannot read ' + FileName);
  SetJsonValue(S, FileName, 'ApiKey', ApiKey);
  SetJsonValue(S, FileName, 'Port', McpPort);
  SetJsonArrayValue(S, FileName, 'RestInstances', InstancesJson);
  SaveJson(FileName, S);

  FileName := ExpandConstant('{app}\PlcSimMCP\appsettings.json');
  if not LoadJson(FileName, S) then
    RaiseException('Cannot read ' + FileName);
  SetJsonValue(S, FileName, 'ApiKey', ApiKey);
  SetJsonValue(S, FileName, 'Port', '{#DefaultPlcSimMcpPort}');
  SetJsonValue(S, FileName, 'ApiVersion', PreferredPlcSimVersion);
  SaveJson(FileName, S);

  InstalledSomething := False;

  if ShouldInstallGit() then begin
    if not InstallWithWinget('Git.Git', ExpandConstant('{cm:DepsInstallingGit}'), ResultCode) then
      MsgBox(FmtMessage(ExpandConstant('{cm:DepsGitFailed}'), [IntToStr(ResultCode)]), mbError, MB_OK)
    else
      InstalledSomething := True;
  end;

  if ShouldInstallPython() then begin
    if not InstallWithWinget('Python.PythonInstallManager', ExpandConstant('{cm:DepsInstallingPython}'), ResultCode) then
      MsgBox(FmtMessage(ExpandConstant('{cm:DepsPythonFailed}'), [IntToStr(ResultCode)]), mbError, MB_OK)
    else begin
      InstalledSomething := True;
      if not InstallPythonRuntime(ResultCode) then
        MsgBox(FmtMessage(ExpandConstant('{cm:DepsPythonRuntimeFailed}'), [IntToStr(ResultCode)]), mbError, MB_OK);
    end;
  end;

  if ShouldInstallVsCode() then begin
    if not InstallWithWinget('Microsoft.VisualStudioCode', ExpandConstant('{cm:DepsInstallingVsCode}'), ResultCode) then
      MsgBox(FmtMessage(ExpandConstant('{cm:DepsVsCodeFailed}'), [IntToStr(ResultCode)]), mbError, MB_OK)
    else
      InstalledSomething := True;
  end;

  if InstalledSomething then
    BroadcastPathChange();
end;
