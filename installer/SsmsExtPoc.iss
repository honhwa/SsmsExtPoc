#ifndef BinDir
  #define BinDir "..\src\SsmsExtPoc\bin\Release"
#endif
#ifndef PkgdefTemplate
  #define PkgdefTemplate "obj\SsmsExtPoc.pkgdef"
#endif
#ifndef AppPublisher
  #define AppPublisher "Andy"
#endif
#define AppVersion GetVersionNumbersString(BinDir + "\SsmsExtPoc.dll")
#define AppVersionShort Copy(AppVersion, 1, RPos(".", AppVersion) - 1)

[Setup]
AppId={{3B7F2A64-91C8-4E5D-A0F3-6C2E8D41B957}
AppName=SSMS Ext PoC
AppVersion={#AppVersionShort}
AppVerName=SSMS Ext PoC {#AppVersionShort}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}
DefaultDirName={commonpf32}\SsmsExtPoc
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=admin
UninstallDisplayName=SSMS Ext PoC（SSMS 19 擴充）
UninstallDisplayIcon={sys}\shell32.dll,165
OutputDir=Output
OutputBaseFilename=SsmsExtPoc-Setup-{#AppVersionShort}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes

[Languages]
Name: "cht"; MessagesFile: "ChineseTraditional.isl"

[Messages]
cht.FinishedLabel=安裝完成。請重新啟動 SSMS 19，在「工具 > SSMS Ext PoC」確認選單。

[Files]
Source: "{#BinDir}\SsmsExtPoc.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\SsmsExtPoc.pdb"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\extension.vsixmanifest"; DestDir: "{code:ExtDir}"; Flags: ignoreversion
Source: "{#PkgdefTemplate}"; Flags: dontcopy

[UninstallDelete]
Type: files; Name: "{code:ExtDir}\SsmsExtPoc.pkgdef"
Type: dirifempty; Name: "{code:ExtDir}"

[Code]
const
  SsmsKey = 'SOFTWARE\Microsoft\Microsoft SQL Server Management Studio\19';
  UserDataName = '19.0_IsoShell';

var
  SsmsRoot: String;

function FindSsmsRoot(): Boolean;
begin
  Result := RegQueryStringValue(HKLM32, SsmsKey, 'SSMSInstallRoot', SsmsRoot)
    and DirExists(AddBackslash(SsmsRoot) + 'Common7\IDE');
end;

function IdeDir(): String;
begin
  Result := AddBackslash(SsmsRoot) + 'Common7\IDE';
end;

function ExtDir(Param: String): String;
begin
  Result := IdeDir() + '\Extensions\SsmsExtPoc';
end;

function SsmsRunning(): Boolean;
var
  Locator, Service, Items: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Items := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''Ssms.exe''');
    Result := Items.Count > 0;
  except
  end;
end;

function EnsureSsmsClosed(Action: String): Boolean;
begin
  Result := True;
  while SsmsRunning() do
  begin
    if SuppressibleMsgBox('SSMS 執行中，請先關閉 SSMS 再' + Action + '。' + #13#10 + '關閉後按「重試」。',
         mbError, MB_RETRYCANCEL, IDCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;

procedure NotifyShell();
var
  Cache: String;
begin
  SaveStringToFile(IdeDir() + '\Extensions\extensions.configurationchanged', '', False);
  Cache := ExpandConstant('{localappdata}\Microsoft\SQL Server Management Studio\' + UserDataName + '\ComponentModelCache');
  if DirExists(Cache) then
    DelTree(Cache, True, True, True);
end;

procedure WritePkgdef();
var
  Lines: TArrayOfString;
  I: Integer;
  Target: String;
begin
  ExtractTemporaryFile('SsmsExtPoc.pkgdef');
  if not LoadStringsFromFile(ExpandConstant('{tmp}\SsmsExtPoc.pkgdef'), Lines) then
    RaiseException('無法讀取 pkgdef 範本。');
  for I := 0 to GetArrayLength(Lines) - 1 do
    StringChangeEx(Lines[I], '$PackageFolder$', RemoveBackslash(ExpandConstant('{app}')), True);
  Target := ExtDir('') + '\SsmsExtPoc.pkgdef';
  ForceDirectories(ExtDir(''));
  if not SaveStringsToUTF8File(Target, Lines, False) then
    RaiseException('無法寫入 ' + Target);
end;

function InitializeSetup(): Boolean;
begin
  Result := FindSsmsRoot();
  if not Result then
  begin
    SuppressibleMsgBox('找不到 SQL Server Management Studio 19，無法安裝。', mbCriticalError, MB_OK, IDOK);
    Exit;
  end;
  Result := EnsureSsmsClosed('安裝');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    WritePkgdef();
    NotifyShell();
  end;
end;

function InitializeUninstall(): Boolean;
begin
  Result := EnsureSsmsClosed('移除');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and FindSsmsRoot() then
    NotifyShell();
end;
