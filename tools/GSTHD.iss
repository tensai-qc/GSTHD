; GSTHD installer (Inno Setup 7), built by Deploy-Release.ps1 from the release package:
;   ISCC /DSourceDir=<package> /DAppVersion=0.10.0 /DDataDir=<lists> /O<output folder> GSTHD.iss
; DataDir holds moved.txt (path, tab, SHA-256 of each version of the images moved since 0.9.0).
; No layouts: GSTHD downloads them. Those of an earlier install are left as they are.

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
function LoadLines(Name: String): TArrayOfString;
begin
  ExtractTemporaryFile(Name);
  if not LoadStringsFromFile(ExpandConstant('{tmp}\' + Name), Result) then
    SetArrayLength(Result, 0);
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
