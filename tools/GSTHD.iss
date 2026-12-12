; GSTHD installer (Inno Setup 7), built by Deploy-Release.ps1 from the release package:
;   ISCC /DSourceDir=<package> /DAppVersion=0.10.0 /DDataDir=<lists> /O<output folder> GSTHD.iss
; DataDir holds published.txt (path, tab, SHA-256 of each layout, template and hints file of the package) and
; known.txt (SHA-256 of every version ever published): a file matching neither was changed by the user.

#ifndef SourceDir
  #error SourceDir (the release package) is required
#endif
#ifndef AppVersion
  #error AppVersion is required
#endif
#ifndef DataDir
  #error DataDir is required
#endif

[Setup]
AppId={{5C0B7E3A-8E61-4C55-9D7B-2C1F4F0A9E37}
AppName=GSTHD
AppVersion={#AppVersion}
AppVerName=GSTHD {#AppVersion}
; Per user, without administrator rights: GSTHD writes next to its exe (settings, downloaded layouts)
PrivilegesRequired=lowest
DefaultDirName={autopf}\GSTHD
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\GSTHD.exe
OutputBaseFilename=GSTHD-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\GSTHD.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\Newtonsoft.Json.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\LICENSE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\oot_places.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\settings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "{#SourceDir}\Resources\*"; DestDir: "{app}\Resources"; Flags: ignoreversion recursesubdirs createallsubdirs
; Layouts, templates and hints: one the user changed is replaced only if they agree
Source: "{#SourceDir}\sometimes_hints.json"; DestDir: "{app}"; Flags: ignoreversion; Check: ShouldReplace
Source: "{#SourceDir}\Layouts\*"; DestDir: "{app}\Layouts"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ShouldReplace
Source: "{#SourceDir}\Templates\*"; DestDir: "{app}\Templates"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist; Check: ShouldReplace
Source: "{#SourceDir}\Hints\*"; DestDir: "{app}\Hints"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist; Check: ShouldReplace
Source: "{#DataDir}\published.txt"; Flags: dontcopy
Source: "{#DataDir}\known.txt"; Flags: dontcopy
Source: "{#DataDir}\moved.txt"; Flags: dontcopy

[InstallDelete]
; Library documentation, delivered by earlier versions
Type: files; Name: "{app}\Newtonsoft.Json.xml"

[Icons]
Name: "{autoprograms}\GSTHD"; Filename: "{app}\GSTHD.exe"
Name: "{autodesktop}\GSTHD"; Filename: "{app}\GSTHD.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GSTHD.exe"; Description: "{cm:LaunchProgram,GSTHD}"; Flags: nowait postinstall skipifsilent

[Code]
var
  Changed: TStringList;   // published files the user changed, kept unless they agree to replace them

function LoadLines(Name: String): TArrayOfString;
begin
  ExtractTemporaryFile(Name);
  if not LoadStringsFromFile(ExpandConstant('{tmp}\' + Name), Result) then
    SetArrayLength(Result, 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  PublishedLines, KnownLines: TArrayOfString;
  KnownList: TStringList;
  I, Tab: Integer;
  Path, NewHash, Hash, List: String;
begin
  Result := '';
  Changed := TStringList.Create;
  Changed.CaseSensitive := False;
  PublishedLines := LoadLines('published.txt');
  KnownLines := LoadLines('known.txt');
  KnownList := TStringList.Create;
  try
    for I := 0 to GetArrayLength(KnownLines) - 1 do
      KnownList.Add(Lowercase(Trim(KnownLines[I])));
    KnownList.Sorted := True;

    for I := 0 to GetArrayLength(PublishedLines) - 1 do
    begin
      Tab := Pos(#9, PublishedLines[I]);
      if Tab = 0 then Continue;
      Path := Copy(PublishedLines[I], 1, Tab - 1);
      NewHash := Lowercase(Trim(Copy(PublishedLines[I], Tab + 1, MaxInt)));
      if not FileExists(ExpandConstant('{app}\') + Path) then Continue;
      Hash := Lowercase(GetSHA256OfFile(ExpandConstant('{app}\') + Path));
      if (Hash <> NewHash) and (KnownList.IndexOf(Hash) < 0) then
        Changed.Add(Path);
    end;
  finally
    KnownList.Free;
  end;

  if Changed.Count > 0 then
  begin
    List := '';
    for I := 0 to Changed.Count - 1 do
      List := List + #13#10 + Changed[I];
    if SuppressibleMsgBox('These files were changed on this computer:' + #13#10 + List + #13#10#13#10 +
      'Replace them with the new versions?', mbConfirmation, MB_YESNO, IDNO) = IDYES then
      Changed.Clear;
  end;
end;

// Images moved to another folder or name: their old copy, unless the user changed it (old layouts find the new
// name through compatibility.json)
procedure DeleteMovedImages;
var
  Lines: TArrayOfString;
  I, Tab: Integer;
  Path: String;
begin
  Lines := LoadLines('moved.txt');
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    Tab := Pos(#9, Lines[I]);
    if Tab = 0 then Continue;
    Path := ExpandConstant('{app}\Resources\') + Copy(Lines[I], 1, Tab - 1);
    if FileExists(Path) and (Lowercase(GetSHA256OfFile(Path)) = Lowercase(Trim(Copy(Lines[I], Tab + 1, MaxInt)))) then
      DeleteFile(Path);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    DeleteMovedImages;
end;

function ShouldReplace: Boolean;
var
  Path: String;
begin
  Path := ExpandConstant(CurrentFilename);
  Path := Copy(Path, Length(ExpandConstant('{app}\')) + 1, MaxInt);
  Result := (Changed = nil) or (Changed.IndexOf(Path) < 0);   // not case-sensitive
end;
