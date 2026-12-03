#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{9E5B3A8C-7D1F-4F2A-8C9E-31A4D8B90E12}
AppName=Waktu Salat
AppVersion={#AppVersion}
AppPublisher=Waktu Salat
PrivilegesRequired=lowest
DefaultDirName={localappdata}\WaktuSholat
DefaultGroupName=Waktu Salat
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
Source: "generated\locations.txt"; Flags: dontcopy

[Icons]
Name: "{group}\Waktu Salat"; Filename: "{app}\WaktuSholat.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WaktuSholat"; ValueData: """{app}\WaktuSholat.exe"""; Flags: uninsdeletevalue; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "WaktuSholat"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\WaktuSholat.exe"; Description: "Jalankan Waktu Salat"; Flags: nowait postinstall skipifsilent

[Code]
type
  TLocationEntry = record
    CountryCode: String;
    CountryName: String;
    Province: String;
    CityKey: String;
    CityName: String;
  end;

var
  LocationPage: TWizardPage;
  ChooseLocationRadio: TNewRadioButton;
  AutoIpRadio: TNewRadioButton;
  CountryCombo: TNewComboBox;
  ProvinceCombo: TNewComboBox;
  CityCombo: TNewComboBox;
  LocationSelectedLabel: TNewStaticText;

  AllEntries: array of TLocationEntry;
  CountryCodes: array of String;
  CountryNames: array of String;
  FilteredProvinces: array of String;
  FilteredCityKeys: array of String;
  FilteredCityNames: array of String;

  SelectedCityKey: String;
  SelectedSummaryText: String;
  IsPopulating: Boolean;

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

function SplitFiveFields(const Line: String; var Entry: TLocationEntry): Boolean;
var
  Rest: String;
  P: Integer;
  Fields: array[0..4] of String;
  Idx: Integer;
begin
  Result := False;
  Rest := Trim(Line);
  for Idx := 0 to 3 do
  begin
    P := Pos('|', Rest);
    if P <= 1 then
      Exit;
    Fields[Idx] := Trim(Copy(Rest, 1, P - 1));
    Rest := Copy(Rest, P + 1, Length(Rest) - P);
  end;
  Fields[4] := Trim(Rest);
  if (Fields[0] = '') or (Fields[1] = '') or (Fields[2] = '') or (Fields[3] = '') or (Fields[4] = '') then
    Exit;

  Entry.CountryCode := Fields[0];
  Entry.CountryName := Fields[1];
  Entry.Province := Fields[2];
  Entry.CityKey := Fields[3];
  Entry.CityName := Fields[4];
  Result := True;
end;

function IndexOfString(const Arr: array of String; Count: Integer; const Value: String): Integer;
var
  I: Integer;
begin
  Result := -1;
  for I := 0 to Count - 1 do
  begin
    if CompareText(Arr[I], Value) = 0 then
    begin
      Result := I;
      Exit;
    end;
  end;
end;

procedure LoadLocationsData();
var
  RawLines: TArrayOfString;
  I, ValidCount, CountryCount: Integer;
  Entry: TLocationEntry;
begin
  ExtractTemporaryFile('locations.txt');
  if not LoadStringsFromFile(ExpandConstant('{tmp}\locations.txt'), RawLines) then
  begin
    SetArrayLength(AllEntries, 0);
    SetArrayLength(CountryCodes, 0);
    SetArrayLength(CountryNames, 0);
    Exit;
  end;

  SetArrayLength(AllEntries, GetArrayLength(RawLines));
  SetArrayLength(CountryCodes, GetArrayLength(RawLines));
  SetArrayLength(CountryNames, GetArrayLength(RawLines));
  ValidCount := 0;
  CountryCount := 0;

  for I := 0 to GetArrayLength(RawLines) - 1 do
  begin
    if SplitFiveFields(RawLines[I], Entry) then
    begin
      AllEntries[ValidCount] := Entry;
      ValidCount := ValidCount + 1;

      if IndexOfString(CountryCodes, CountryCount, Entry.CountryCode) < 0 then
      begin
        CountryCodes[CountryCount] := Entry.CountryCode;
        CountryNames[CountryCount] := Entry.CountryName;
        CountryCount := CountryCount + 1;
      end;
    end;
  end;

  SetArrayLength(AllEntries, ValidCount);
  SetArrayLength(CountryCodes, CountryCount);
  SetArrayLength(CountryNames, CountryCount);
end;

procedure UpdateLocationSummary();
var
  CountryName, ProvinceName: String;
  CIdx, PIdx, CityIdx: Integer;
begin
  if AutoIpRadio.Checked then
  begin
    SelectedCityKey := '';
    SelectedSummaryText := 'Deteksi otomatis melalui IP saat pertama kali dijalankan';
  end
  else
  begin
    CIdx := CountryCombo.ItemIndex;
    PIdx := ProvinceCombo.ItemIndex;
    CityIdx := CityCombo.ItemIndex;
    if (CIdx >= 0) and (PIdx >= 0) and (CityIdx >= 0) then
    begin
      CountryName := CountryNames[CIdx];
      ProvinceName := FilteredProvinces[PIdx];
      SelectedCityKey := FilteredCityKeys[CityIdx];
      SelectedSummaryText := FilteredCityNames[CityIdx] + ', ' + ProvinceName + ', ' + CountryName;
    end
    else
    begin
      SelectedCityKey := '';
      SelectedSummaryText := 'Kota Jakarta, DKI Jakarta, Indonesia';
    end;
  end;

  LocationSelectedLabel.Caption := 'Lokasi dipilih: ' + SelectedSummaryText;
end;

procedure PopulateCityCombo(const CountryCode, Province, PreferredCityKey: String);
var
  I, Count, TargetIdx: Integer;
begin
  SetArrayLength(FilteredCityKeys, GetArrayLength(AllEntries));
  SetArrayLength(FilteredCityNames, GetArrayLength(AllEntries));
  CityCombo.Items.Clear;
  Count := 0;
  TargetIdx := 0;

  for I := 0 to GetArrayLength(AllEntries) - 1 do
  begin
    if (CompareText(AllEntries[I].CountryCode, CountryCode) = 0) and
       (CompareText(AllEntries[I].Province, Province) = 0) then
    begin
      FilteredCityKeys[Count] := AllEntries[I].CityKey;
      FilteredCityNames[Count] := AllEntries[I].CityName;
      CityCombo.Items.Add(AllEntries[I].CityName);
      if (PreferredCityKey <> '') and (CompareText(AllEntries[I].CityKey, PreferredCityKey) = 0) then
        TargetIdx := Count;
      Count := Count + 1;
    end;
  end;

  SetArrayLength(FilteredCityKeys, Count);
  SetArrayLength(FilteredCityNames, Count);
  if Count > 0 then
    CityCombo.ItemIndex := TargetIdx
  else
    CityCombo.ItemIndex := -1;
end;

procedure PopulateProvinceCombo(const CountryCode, PreferredProvince, PreferredCityKey: String);
var
  I, Count, TargetIdx: Integer;
  ChosenProvince: String;
begin
  SetArrayLength(FilteredProvinces, GetArrayLength(AllEntries));
  ProvinceCombo.Items.Clear;
  Count := 0;
  TargetIdx := 0;

  for I := 0 to GetArrayLength(AllEntries) - 1 do
  begin
    if CompareText(AllEntries[I].CountryCode, CountryCode) = 0 then
    begin
      if IndexOfString(FilteredProvinces, Count, AllEntries[I].Province) < 0 then
      begin
        FilteredProvinces[Count] := AllEntries[I].Province;
        ProvinceCombo.Items.Add(AllEntries[I].Province);
        if (PreferredProvince <> '') and (CompareText(AllEntries[I].Province, PreferredProvince) = 0) then
          TargetIdx := Count;
        Count := Count + 1;
      end;
    end;
  end;

  SetArrayLength(FilteredProvinces, Count);
  if Count > 0 then
  begin
    ProvinceCombo.ItemIndex := TargetIdx;
    ChosenProvince := FilteredProvinces[TargetIdx];
  end
  else
  begin
    ProvinceCombo.ItemIndex := -1;
    ChosenProvince := '';
  end;

  PopulateCityCombo(CountryCode, ChosenProvince, PreferredCityKey);
end;

procedure SyncComboEnabledState();
var
  ManualMode: Boolean;
begin
  ManualMode := ChooseLocationRadio.Checked;
  CountryCombo.Enabled := ManualMode;
  ProvinceCombo.Enabled := ManualMode;
  CityCombo.Enabled := ManualMode;
end;

procedure OnCountryComboChange(Sender: TObject);
var
  Idx: Integer;
  Code, PrefProv, PrefCity: String;
begin
  if IsPopulating then
    Exit;

  Idx := CountryCombo.ItemIndex;
  if (Idx < 0) or (Idx >= GetArrayLength(CountryCodes)) then
    Exit;

  IsPopulating := True;
  try
    Code := CountryCodes[Idx];
    if CompareText(Code, 'ID') = 0 then
    begin
      PrefProv := 'DKI Jakarta';
      PrefCity := '1301';
    end
    else
    begin
      PrefProv := '';
      PrefCity := '';
    end;
    PopulateProvinceCombo(Code, PrefProv, PrefCity);
    UpdateLocationSummary();
  finally
    IsPopulating := False;
  end;
end;

procedure OnProvinceComboChange(Sender: TObject);
var
  CIdx, PIdx: Integer;
begin
  if IsPopulating then
    Exit;

  CIdx := CountryCombo.ItemIndex;
  PIdx := ProvinceCombo.ItemIndex;
  if (CIdx < 0) or (PIdx < 0) then
    Exit;

  IsPopulating := True;
  try
    PopulateCityCombo(CountryCodes[CIdx], FilteredProvinces[PIdx], '');
    UpdateLocationSummary();
  finally
    IsPopulating := False;
  end;
end;

procedure OnCityComboChange(Sender: TObject);
begin
  if IsPopulating then
    Exit;
  UpdateLocationSummary();
end;

procedure OnLocationModeClick(Sender: TObject);
begin
  SyncComboEnabledState();
  UpdateLocationSummary();
end;

procedure InitializeWizard();
var
  CountryLabel, ProvinceLabel, CityLabel: TNewStaticText;
  I, DefaultCountryIdx: Integer;
begin
  LoadLocationsData();

  LocationPage := CreateCustomPage(
    wpSelectTasks,
    'Pilih Lokasi Salat',
    'Pilih negara, provinsi, dan kabupaten/kota agar jadwal langsung akurat saat aplikasi berjalan pertama kali.');

  ChooseLocationRadio := TNewRadioButton.Create(LocationPage);
  ChooseLocationRadio.Parent := LocationPage.Surface;
  ChooseLocationRadio.Left := 0;
  ChooseLocationRadio.Top := 0;
  ChooseLocationRadio.Width := LocationPage.SurfaceWidth;
  ChooseLocationRadio.Caption := 'Pilih lokasi sekarang (diurutkan sesuai abjad):';
  ChooseLocationRadio.Checked := True;
  ChooseLocationRadio.OnClick := @OnLocationModeClick;

  CountryLabel := TNewStaticText.Create(LocationPage);
  CountryLabel.Parent := LocationPage.Surface;
  CountryLabel.Left := ScaleX(18);
  CountryLabel.Top := ChooseLocationRadio.Top + ChooseLocationRadio.Height + ScaleY(8);
  CountryLabel.Caption := 'Negara:';

  CountryCombo := TNewComboBox.Create(LocationPage);
  CountryCombo.Parent := LocationPage.Surface;
  CountryCombo.Left := ScaleX(18);
  CountryCombo.Top := CountryLabel.Top + CountryLabel.Height + ScaleY(3);
  CountryCombo.Width := LocationPage.SurfaceWidth - ScaleX(18);
  CountryCombo.Style := csDropDownList;
  CountryCombo.OnChange := @OnCountryComboChange;

  ProvinceLabel := TNewStaticText.Create(LocationPage);
  ProvinceLabel.Parent := LocationPage.Surface;
  ProvinceLabel.Left := ScaleX(18);
  ProvinceLabel.Top := CountryCombo.Top + CountryCombo.Height + ScaleY(8);
  ProvinceLabel.Caption := 'Provinsi / Wilayah:';

  ProvinceCombo := TNewComboBox.Create(LocationPage);
  ProvinceCombo.Parent := LocationPage.Surface;
  ProvinceCombo.Left := ScaleX(18);
  ProvinceCombo.Top := ProvinceLabel.Top + ProvinceLabel.Height + ScaleY(3);
  ProvinceCombo.Width := LocationPage.SurfaceWidth - ScaleX(18);
  ProvinceCombo.Style := csDropDownList;
  ProvinceCombo.OnChange := @OnProvinceComboChange;

  CityLabel := TNewStaticText.Create(LocationPage);
  CityLabel.Parent := LocationPage.Surface;
  CityLabel.Left := ScaleX(18);
  CityLabel.Top := ProvinceCombo.Top + ProvinceCombo.Height + ScaleY(8);
  CityLabel.Caption := 'Kabupaten / Kota:';

  CityCombo := TNewComboBox.Create(LocationPage);
  CityCombo.Parent := LocationPage.Surface;
  CityCombo.Left := ScaleX(18);
  CityCombo.Top := CityLabel.Top + CityLabel.Height + ScaleY(3);
  CityCombo.Width := LocationPage.SurfaceWidth - ScaleX(18);
  CityCombo.Style := csDropDownList;
  CityCombo.OnChange := @OnCityComboChange;

  AutoIpRadio := TNewRadioButton.Create(LocationPage);
  AutoIpRadio.Parent := LocationPage.Surface;
  AutoIpRadio.Left := 0;
  AutoIpRadio.Top := CityCombo.Top + CityCombo.Height + ScaleY(12);
  AutoIpRadio.Width := LocationPage.SurfaceWidth;
  AutoIpRadio.Caption := 'Deteksi otomatis melalui IP saat pertama kali dijalankan';
  AutoIpRadio.OnClick := @OnLocationModeClick;

  LocationSelectedLabel := TNewStaticText.Create(LocationPage);
  LocationSelectedLabel.Parent := LocationPage.Surface;
  LocationSelectedLabel.Left := 0;
  LocationSelectedLabel.Top := AutoIpRadio.Top + AutoIpRadio.Height + ScaleY(10);
  LocationSelectedLabel.Width := LocationPage.SurfaceWidth;

  IsPopulating := True;
  try
    DefaultCountryIdx := 0;
    for I := 0 to GetArrayLength(CountryCodes) - 1 do
    begin
      CountryCombo.Items.Add(CountryNames[I]);
      if CompareText(CountryCodes[I], 'ID') = 0 then
        DefaultCountryIdx := I;
    end;

    if GetArrayLength(CountryCodes) > 0 then
    begin
      CountryCombo.ItemIndex := DefaultCountryIdx;
      PopulateProvinceCombo(CountryCodes[DefaultCountryIdx], 'DKI Jakarta', '1301');
    end;

    SyncComboEnabledState();
    UpdateLocationSummary();
  finally
    IsPopulating := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if (CurStep = ssPostInstall) and (not WizardSilent()) and ChooseLocationRadio.Checked and (SelectedCityKey <> '') then
  begin
    Exec(
      ExpandConstant('{app}\WaktuSholat.exe'),
      '--set-city ' + SelectedCityKey,
      '',
      SW_HIDE,
      ewWaitUntilTerminated,
      ResultCode);
  end;

  if (CurStep = ssDone) and (ExpandConstant('{param:AUTOUPDATE|0}') = '1') then
  begin
    Exec(
      ExpandConstant('{app}\WaktuSholat.exe'),
      '',
      '',
      SW_SHOWNORMAL,
      ewNoWait,
      ResultCode);
  end;
end;
