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
Source: "generated\cities.txt"; Flags: dontcopy

[Icons]
Name: "{group}\Waktu Sholat"; Filename: "{app}\WaktuSholat.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WaktuSholat"; ValueData: """{app}\WaktuSholat.exe"""; Flags: uninsdeletevalue; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "WaktuSholat"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\WaktuSholat.exe"; Description: "Jalankan Waktu Sholat"; Flags: nowait postinstall skipifsilent

[Code]
var
  LocationPage: TWizardPage;
  LocationSearchEdit: TNewEdit;
  LocationListBox: TNewListBox;
  LocationSelectedLabel: TNewStaticText;
  AllCityIds: array of String;
  AllCityLabels: array of String;
  FilteredCityIds: array of String;
  FilteredCityLabels: array of String;
  SelectedCityId: String;
  SelectedCityLabel: String;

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

procedure LoadCityListData();
var
  RawLines: TArrayOfString;
  I, PipePos, ValidCount: Integer;
  LineText, CityId, CityLabel: String;
begin
  ExtractTemporaryFile('cities.txt');
  if not LoadStringsFromFile(ExpandConstant('{tmp}\cities.txt'), RawLines) then
  begin
    SetArrayLength(AllCityIds, 0);
    SetArrayLength(AllCityLabels, 0);
    Exit;
  end;

  SetArrayLength(AllCityIds, GetArrayLength(RawLines));
  SetArrayLength(AllCityLabels, GetArrayLength(RawLines));
  ValidCount := 0;

  for I := 0 to GetArrayLength(RawLines) - 1 do
  begin
    LineText := Trim(RawLines[I]);
    PipePos := Pos('|', LineText);
    if PipePos > 1 then
    begin
      CityId := Trim(Copy(LineText, 1, PipePos - 1));
      CityLabel := Trim(Copy(LineText, PipePos + 1, Length(LineText) - PipePos));
      if (CityId <> '') and (CityLabel <> '') then
      begin
        AllCityIds[ValidCount] := CityId;
        AllCityLabels[ValidCount] := CityLabel;
        ValidCount := ValidCount + 1;
      end;
    end;
  end;

  SetArrayLength(AllCityIds, ValidCount);
  SetArrayLength(AllCityLabels, ValidCount);
end;

function MatchesAllTokens(const Text, Query: String): Boolean;
var
  Remaining, Token, LowerText: String;
  SpacePos: Integer;
begin
  Result := True;
  Remaining := Trim(Lowercase(Query));
  if Remaining = '' then
    Exit;

  LowerText := Lowercase(Text);
  while Remaining <> '' do
  begin
    SpacePos := Pos(' ', Remaining);
    if SpacePos > 0 then
    begin
      Token := Trim(Copy(Remaining, 1, SpacePos - 1));
      Remaining := Trim(Copy(Remaining, SpacePos + 1, Length(Remaining) - SpacePos));
    end
    else
    begin
      Token := Remaining;
      Remaining := '';
    end;

    if (Token <> '') and (Pos(Token, LowerText) = 0) then
    begin
      Result := False;
      Exit;
    end;
  end;
end;

procedure UpdateSelectedLabel();
begin
  if SelectedCityLabel = '' then
    LocationSelectedLabel.Caption := 'Lokasi dipilih: Deteksi otomatis lewat IP'
  else
    LocationSelectedLabel.Caption := 'Lokasi dipilih: ' + SelectedCityLabel;
end;

procedure PopulateLocationList(const Query: String);
var
  I, MatchCount, TargetIdx, MaxAlloc: Integer;
  AutoLabel: String;
  IsEmptyQuery: Boolean;
begin
  IsEmptyQuery := Trim(Query) = '';
  MaxAlloc := GetArrayLength(AllCityIds) + 1;
  SetArrayLength(FilteredCityIds, MaxAlloc);
  SetArrayLength(FilteredCityLabels, MaxAlloc);
  LocationListBox.Items.Clear;
  MatchCount := 0;

  if IsEmptyQuery then
  begin
    AutoLabel := 'Deteksi otomatis lewat IP saat pertama dijalankan';
    FilteredCityIds[MatchCount] := '';
    FilteredCityLabels[MatchCount] := AutoLabel;
    LocationListBox.Items.Add(AutoLabel);
    MatchCount := MatchCount + 1;
  end;

  for I := 0 to GetArrayLength(AllCityIds) - 1 do
  begin
    if MatchesAllTokens(AllCityLabels[I], Query) then
    begin
      FilteredCityIds[MatchCount] := AllCityIds[I];
      FilteredCityLabels[MatchCount] := AllCityLabels[I];
      LocationListBox.Items.Add(AllCityLabels[I]);
      MatchCount := MatchCount + 1;
    end;
  end;

  SetArrayLength(FilteredCityIds, MatchCount);
  SetArrayLength(FilteredCityLabels, MatchCount);

  if MatchCount > 0 then
  begin
    TargetIdx := 0;
    for I := 0 to MatchCount - 1 do
    begin
      if FilteredCityIds[I] = SelectedCityId then
      begin
        TargetIdx := I;
        Break;
      end;
    end;
    LocationListBox.ItemIndex := TargetIdx;
    SelectedCityId := FilteredCityIds[TargetIdx];
    SelectedCityLabel := FilteredCityLabels[TargetIdx];
  end
  else
  begin
    LocationListBox.ItemIndex := -1;
  end;

  UpdateSelectedLabel();
end;

procedure OnLocationSearchChange(Sender: TObject);
begin
  PopulateLocationList(LocationSearchEdit.Text);
end;

procedure OnLocationListClick(Sender: TObject);
var
  Idx: Integer;
begin
  Idx := LocationListBox.ItemIndex;
  if (Idx >= 0) and (Idx < GetArrayLength(FilteredCityIds)) then
  begin
    SelectedCityId := FilteredCityIds[Idx];
    SelectedCityLabel := FilteredCityLabels[Idx];
    UpdateSelectedLabel();
  end;
end;

procedure InitializeWizard();
var
  SearchPrompt: TNewStaticText;
begin
  LoadCityListData();
  SelectedCityId := '';
  SelectedCityLabel := 'Deteksi otomatis lewat IP saat pertama dijalankan';

  LocationPage := CreateCustomPage(
    wpSelectTasks,
    'Pilih Lokasi Sholat',
    'Pilih kota atau kabupaten Anda agar jadwal langsung akurat saat aplikasi berjalan pertama kali.');

  SearchPrompt := TNewStaticText.Create(LocationPage);
  SearchPrompt.Parent := LocationPage.Surface;
  SearchPrompt.Left := 0;
  SearchPrompt.Top := 0;
  SearchPrompt.Caption := 'Cari nama kota atau provinsi (misal: Cilacap atau Jawa Tengah):';

  LocationSearchEdit := TNewEdit.Create(LocationPage);
  LocationSearchEdit.Parent := LocationPage.Surface;
  LocationSearchEdit.Left := 0;
  LocationSearchEdit.Top := SearchPrompt.Top + SearchPrompt.Height + ScaleY(6);
  LocationSearchEdit.Width := LocationPage.SurfaceWidth;
  LocationSearchEdit.OnChange := @OnLocationSearchChange;

  LocationListBox := TNewListBox.Create(LocationPage);
  LocationListBox.Parent := LocationPage.Surface;
  LocationListBox.Left := 0;
  LocationListBox.Top := LocationSearchEdit.Top + LocationSearchEdit.Height + ScaleY(8);
  LocationListBox.Width := LocationPage.SurfaceWidth;
  LocationListBox.Height := ScaleY(140);
  LocationListBox.OnClick := @OnLocationListClick;

  LocationSelectedLabel := TNewStaticText.Create(LocationPage);
  LocationSelectedLabel.Parent := LocationPage.Surface;
  LocationSelectedLabel.Left := 0;
  LocationSelectedLabel.Top := LocationListBox.Top + LocationListBox.Height + ScaleY(8);
  LocationSelectedLabel.Width := LocationPage.SurfaceWidth;

  PopulateLocationList('');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if (CurStep = ssPostInstall) and (SelectedCityId <> '') then
  begin
    Exec(
      ExpandConstant('{app}\WaktuSholat.exe'),
      '--set-city ' + SelectedCityId,
      '',
      SW_HIDE,
      ewWaitUntilTerminated,
      ResultCode);
  end;
end;
