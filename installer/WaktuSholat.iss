[Setup]
AppId={{9E5B3A8C-7D1F-4F2A-8C9E-31A4D8B90E12}
AppName=Waktu Sholat
AppVersion=1.0.0
AppPublisher=Waktu Sholat
PrivilegesRequired=lowest
DefaultDirName={localappdata}\WaktuSholat
DefaultGroupName=Waktu Sholat
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=WaktuSholat-Setup
SetupIconFile=..\src\WaktuSholat.App\Assets\app.ico
UninstallDisplayIcon={app}\WaktuSholat.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=force

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "autostart"; Description: "Mulai otomatis saat Windows menyala / Start automatically with Windows"; Flags: checkedonce

[Files]
Source: "..\src\WaktuSholat.App\bin\Release\net48\WaktuSholat.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\WaktuSholat.App\bin\Release\net48\WaktuSholat.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\WaktuSholat.App\bin\Release\net48\*.exe.config"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\Waktu Sholat"; Filename: "{app}\WaktuSholat.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WaktuSholat"; ValueData: """{app}\WaktuSholat.exe"""; Flags: uninsdeletevalue; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "WaktuSholat"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\WaktuSholat.exe"; Description: "Jalankan Waktu Sholat"; Flags: nowait postinstall skipifsilent

[Code]
procedure CloseRunningApp();
var
  ResultCode: Integer;
  Attempts: Integer;
begin
  Attempts := 0;
  while CheckForMutexes('Local\WaktuSholat_SingleInstance_Mutex') and (Attempts < 10) do
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM WaktuSholat.exe /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(300);
    Attempts := Attempts + 1;
  end;
end;

function InitializeSetup(): Boolean;
begin
  CloseRunningApp();
  Result := True;
end;

function InitializeUninstall(): Boolean;
begin
  CloseRunningApp();
  Result := True;
end;
