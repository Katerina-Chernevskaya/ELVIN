#if Ver != EncodeVer(6, 7, 4)
  #error Use Inno Setup 6.7.4
#endif
#define ProductId "ELVIN.Desktop.Companion"
#define InstallDir "{localappdata}\Programs\ELVIN"
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"
#define AppExe "Elvin.App.exe"

[Setup]
AppId={#ProductId}
AppName=ELVIN
AppPublisher=Katerina Chernevskaya
AppPublisherURL=https://github.com/Katerina-Chernevskaya/ELVIN
AppCopyright=© 2026 Katerina Chernevskaya
VersionInfoCompany=Katerina Chernevskaya
VersionInfoCopyright=© 2026 Katerina Chernevskaya
VersionInfoProductTextVersion={#AppVersion}+{#Revision}
AppVersion={#AppVersion}
AppVerName=ELVIN Desktop Companion {#AppVersion} ({#Rid})
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName=ELVIN
VersionInfoDescription=ELVIN Desktop Companion Setup ({#Rid})
DefaultDirName={#InstallDir}
PrivilegesRequired=lowest
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
AlwaysShowDirOnReadyPage=yes
WizardStyle=modern
SetupIconFile=..\assets\branding\elvin.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName=ELVIN
AppMutex=Local\ELVIN.Desktop.Companion
SetupMutex=Local\ELVIN.Desktop.Setup
CloseApplications=no
RestartApplications=no
MinVersion=10.0.19041
#if Rid == "win-arm64"
#define RuntimeArch "ARM64"
#define Machine "$AA64"
ArchitecturesAllowed=arm64
#elif Rid == "win-x64"
#define RuntimeArch "X64"
#define Machine "$8664"
ArchitecturesAllowed=x64os
#else
  #error Unsupported Windows payload
#endif
ArchitecturesInstallIn64BitMode=win64
OutputDir={#Output}
OutputBaseFilename=ELVIN-{#AppVersion}-Setup-{#Rid}
Compression=lzma2/fast
SolidCompression=yes

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked
Name: startup; Description: "Start ELVIN when I sign in"; Flags: unchecked; Check: OfferStartup

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "{#Inventory}"; DestDir: "{app}"; DestName: "payload.sha256"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\ELVIN"; Filename: "{app}\{#AppExe}"
Name: "{userdesktop}\ELVIN"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "ELVIN"; ValueData: """{app}\{#AppExe}"""; Tasks: startup; Check: OfferStartup; Flags: createvalueifdoesntexist

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch ELVIN"; Flags: nowait postinstall skipifsilent

[Code]
var
  PreviousFiles: TArrayOfString;
  Upgrading: Boolean;

function OfferStartup: Boolean;
begin
  Result := not Upgrading and not RegValueExists(HKCU, '{#RunKey}', 'ELVIN');
end;

function InstalledCommand: String;
begin
  Result := ExpandConstant('"{#InstallDir}\{#AppExe}"');
end;

procedure InitializeWizard;
var
  Command: String;
begin
  Upgrading := GetPreviousData('Architecture', '') <> '';
  if RegValueExists(HKCU, '{#RunKey}', 'ELVIN') and not WizardSilent then
    if not RegQueryStringValue(HKCU, '{#RunKey}', 'ELVIN', Command) or
       (CompareText(Command, InstalledCommand) <> 0) then
      MsgBox('An existing startup entry will not be changed. To switch from a development copy, open the installed ELVIN Settings, enable Start ELVIN with Windows and apply.', mbInformation, MB_OK);
end;

function Attributes(Path: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function IsLink(Path: String): Boolean;
var
  Flags: LongWord;
begin
  Flags := Attributes(Path);
  if Flags = $FFFFFFFF then
    Result := not (DLLGetLastError in [2, 3])
  else
    Result := (Flags and $400) <> 0;
end;

function SafeTree(Path: String; Depth: Integer): Boolean;
var
  Item: TFindRec;
begin
  Result := False;
  if (Depth > 32) or IsLink(Path) or FileExists(Path) then exit;
  if DirExists(Path) then begin
    if not FindFirst(Path + '\*', Item) then exit;
    try
      repeat
        if (Item.Name <> '.') and (Item.Name <> '..') then begin
          if (Item.Attributes and $400) <> 0 then exit;
          if (Item.Attributes and $10) <> 0 then
            if not SafeTree(Path + '\' + Item.Name, Depth + 1) then exit;
        end;
      until not FindNext(Item);
    finally
      FindClose(Item);
    end;
  end;
  Result := True;
end;

function SafeShortcut(Path: String): Boolean;
var
  Shell, Link: Variant;
begin
  Result := False;
  if IsLink(Path) or DirExists(Path) then exit;
  if not FileExists(Path) then begin
    Result := True;
    exit;
  end;
  try
    Shell := CreateOleObject('WScript.Shell');
    Link := Shell.CreateShortcut(Path);
    Result := (CompareText(Link.TargetPath, ExpandConstant('{#InstallDir}\{#AppExe}')) = 0) and
              (Link.Arguments = '');
  except
    Result := False;
  end;
end;

function SafeDestination: Boolean;
var
  Root: String;
begin
  Root := ExpandConstant('{#InstallDir}');
  Result := (CompareText(ExpandConstant('{app}'), Root) = 0) and
    not IsLink(ExtractFileDir(Root)) and SafeTree(Root, 0) and
    SafeShortcut(ExpandConstant('{userprograms}\ELVIN.lnk')) and
    SafeShortcut(ExpandConstant('{userdesktop}\ELVIN.lnk'));
end;

function InitializeUninstall: Boolean;
begin
  Result := SafeDestination;
  if not Result then
    SuppressibleMsgBox('Check the ELVIN directory for links and verify shortcut ownership before removing ELVIN.', mbError, MB_OK, IDOK);
end;

function HasContents(Path: String): Boolean;
var
  Item: TFindRec;
begin
  Result := False;
  if FindFirst(Path + '\*', Item) then begin
    try
      repeat
        if (Item.Name <> '.') and (Item.Name <> '..') then begin
          Result := True;
          exit;
        end;
      until not FindNext(Item);
    finally
      FindClose(Item);
    end;
  end;
end;

function NativeBinary(Path: String): Boolean;
var
  Data: AnsiString;
  Offset: Integer;
begin
  Result := False;
  if not LoadStringFromFile(Path, Data) then exit;
  if Length(Data) < 64 then exit;
  if (Copy(Data, 1, 2) <> 'MZ') or (Ord(Data[63]) <> 0) or (Ord(Data[64]) <> 0) then exit;
  Offset := Ord(Data[61]) + 256 * Ord(Data[62]);
  if Length(Data) < Offset + 6 then exit;
  Result := (Copy(Data, Offset + 1, 4) = 'PE'#0#0) and
    (Ord(Data[Offset + 5]) + 256 * Ord(Data[Offset + 6]) = {#Machine});
end;

function ReleasePatch(Version: String): Integer;
var
  Patch: String;
begin
  Patch := Copy(Version, 6, MaxInt);
  Result := StrToIntDef(Patch, -1);
  if (Version <> '10.0.' + IntToStr(Result)) then Result := -1;
end;

function HasCore(Root: String; Minimum: Integer): Boolean;
var
  Item: TFindRec;
  Core, Base: String;
begin
  Result := False;
  Base := Root + '\shared\Microsoft.NETCore.App\';
  if not FindFirst(Base + '10.0.*', Item) then exit;
  try
    repeat
      Core := Base + Item.Name + '\';
      if (ReleasePatch(Item.Name) >= Minimum) and
         FileExists(Core + 'System.Private.CoreLib.dll') and
         NativeBinary(Root + '\host\fxr\' + Item.Name + '\hostfxr.dll') and
         NativeBinary(Core + 'coreclr.dll') then begin
        Result := True;
        exit;
      end;
    until not FindNext(Item);
  finally
    FindClose(Item);
  end;
end;

function HasRuntime(Root: String): Boolean;
var
  Item: TFindRec;
  Desktop: String;
  Patch: Integer;
begin
  Result := False;
  Desktop := Root + '\shared\Microsoft.WindowsDesktop.App\';
  if not FindFirst(Desktop + '10.0.*', Item) then exit;
  try
    repeat
      Patch := ReleasePatch(Item.Name);
      if (Patch >= 16) and
         FileExists(Desktop + Item.Name + '\PresentationFramework.dll') and
         FileExists(Desktop + Item.Name + '\Microsoft.WindowsDesktop.App.runtimeconfig.json') and
         NativeBinary(Desktop + Item.Name + '\PresentationNative_cor3.dll') and HasCore(Root, Patch) then begin
        Result := True;
        exit;
      end;
    until not FindNext(Item);
  finally
    FindClose(Item);
  end;
end;

function RuntimeRoot: String;
begin
  Result := GetEnv('DOTNET_ROOT_{#RuntimeArch}');
  if Result = '' then Result := GetEnv('DOTNET_ROOT');
  if Result = '' then Result := ExpandConstant('{commonpf64}\dotnet');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Root, Inventory: String;
  Installed, Candidate: Int64;
begin
  Root := ExpandConstant('{#InstallDir}');
  if not HasRuntime(RuntimeRoot) then begin
    Result := 'ELVIN requires the .NET 10 Desktop Runtime for Windows {#RuntimeArch}. ' +
      'Cancel setup, install the latest matching Desktop Runtime (10.0.16 or later 10.0.x) from Microsoft, then retry: ' +
      'https://dotnet.microsoft.com/download/dotnet/10.0';
    Log(Result);
    exit;
  end;
  Result := 'Check the fixed ELVIN directory for links or overrides and verify ELVIN shortcut ownership.';
  if not SafeDestination then exit;
  Result := 'Exit ELVIN from its tray menu, including any development copy, and retry.';
  if CheckForMutexes('Local\ELVIN.Desktop.Companion') then exit;
  if Upgrading then begin
    Result := 'Uninstall the other ELVIN architecture first. Your settings will be retained.';
    if GetPreviousData('Architecture', '') <> '{#Rid}' then exit;
    Result := 'Cannot downgrade ELVIN or verify the installed version.';
    if not StrToVersion(GetPreviousData('Version', ''), Installed) or
       not StrToVersion('{#AppVersion}', Candidate) then exit;
    if ComparePackedVersion(Installed, Candidate) > 0 then exit;
    Result := 'Cannot verify the previous file inventory. Uninstall ELVIN before reinstalling.';
    Inventory := Root + '\payload.sha256';
    if not FileExists(Inventory) then exit;
    if CompareText(GetSHA256OfFile(Inventory), GetPreviousData('Inventory', '')) <> 0 then exit;
    if not LoadStringsFromFile(Inventory, PreviousFiles) then exit;
  end else begin
    Result := 'The destination is not empty. Move unrelated files or uninstall the existing copy first.';
    if HasContents(Root) then exit;
  end;
  if WizardIsTaskSelected('startup') and (Length(InstalledCommand) > 260) then begin
    Result := 'Startup command exceeds 260 characters. Deselect startup to continue.';
    exit;
  end;
  Result := '';
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'Architecture', '{#Rid}');
  SetPreviousData(PreviousDataKey, 'Version', '{#AppVersion}');
  SetPreviousData(PreviousDataKey, 'Inventory', '{#InventoryHash}');
end;

procedure CurStepChanged(Step: TSetupStep);
var
  Current: TStringList;
  Index: Integer;
  Entry, Relative, Target, Parent, Root: String;
begin
  if (Step <> ssPostInstall) or not Upgrading then exit;
  Root := ExpandConstant('{app}');
  if not SafeDestination then exit;
  if not WizardIsTaskSelected('desktopicon') and FileExists(ExpandConstant('{userdesktop}\ELVIN.lnk')) then
    if not DeleteFile(ExpandConstant('{userdesktop}\ELVIN.lnk')) then Log('Cannot retire desktop shortcut.');
  Current := TStringList.Create;
  try
    Current.LoadFromFile(Root + '\payload.sha256');
    for Index := 0 to Current.Count - 1 do
      Current[Index] := Copy(Current[Index], 67, MaxInt);
    Current.Sorted := True;
    for Index := 0 to GetArrayLength(PreviousFiles) - 1 do begin
      Entry := PreviousFiles[Index];
      Relative := Copy(Entry, 67, MaxInt);
      if (Relative = '') or (Pos('..', Relative) > 0) or (Pos(':', Relative) > 0) or
         (Pos('/', Relative) > 0) or (Relative[1] = '\') or (Current.IndexOf(Relative) >= 0) then continue;
      Target := Root + '\' + Relative;
      Parent := ExtractFileDir(Target);
      while (Length(Parent) > Length(Root)) and not IsLink(Parent) do Parent := ExtractFileDir(Parent);
      if (Parent = Root) and not IsLink(Target) and FileExists(Target) and (CompareText(GetSHA256OfFile(Target), Copy(Entry, 1, 64)) = 0) then
        if not DeleteFile(Target) then Log('Could not remove a retired ELVIN file.');
    end;
  finally
    Current.Free;
  end;
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command: String;
begin
  if (Step = usPostUninstall) and RegQueryStringValue(HKCU, '{#RunKey}', 'ELVIN', Command) and
     (CompareText(Command, InstalledCommand) = 0) then
    if not RegDeleteValue(HKCU, '{#RunKey}', 'ELVIN') then Log('Unable to remove the matching startup entry.');
end;
