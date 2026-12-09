#ifndef AppVersion
  #define AppVersion "1.4.0"
#endif

[Setup]
AppId={{9E5B3A8C-7D1F-4F2A-8C9E-31A4D8B90E12}
AppName=Pause For Prayer
AppVersion={#AppVersion}
AppPublisher=Rifqi Hanif Sulthani
AppPublisherURL=https://github.com/hanifqq/PauseForPrayer
AppSupportURL=https://github.com/hanifqq/PauseForPrayer/issues
AppUpdatesURL=https://github.com/hanifqq/PauseForPrayer/releases
AppCopyright=Copyright 2026 Rifqi Hanif Sulthani
VersionInfoCompany=Rifqi Hanif Sulthani
VersionInfoCopyright=Copyright 2026 Rifqi Hanif Sulthani
VersionInfoProductName=Pause For Prayer
VersionInfoDescription=Pemasang Pause For Prayer
VersionInfoVersion={#AppVersion}.0
PrivilegesRequired=lowest
DefaultDirName={localappdata}\WaktuSholat
DefaultGroupName=Pause For Prayer
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=WaktuSholat-Setup
SetupIconFile=..\src\WaktuSholat.App\Assets\app.ico
UninstallDisplayIcon={app}\WaktuSholat.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no
ShowLanguageDialog=yes
LanguageDetectionMethod=none

[Languages]
Name: "indonesian"; MessagesFile: "Languages\Indonesian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
indonesian.TaskAutoStart=Mulai otomatis saat Windows menyala
english.TaskAutoStart=Start automatically with Windows
indonesian.RunLaunchApp=Jalankan Pause For Prayer
english.RunLaunchApp=Launch Pause For Prayer
indonesian.LocationPageTitle=Pilih Lokasi Salat
english.LocationPageTitle=Select Prayer Location
indonesian.LocationPageSubTitle=Pilih negara, provinsi, dan kabupaten/kota agar jadwal langsung akurat saat aplikasi berjalan pertama kali.
english.LocationPageSubTitle=Choose your country, province, and city so schedules are accurate on first launch.
indonesian.ChooseLocationRadio=Pilih lokasi sekarang (dapat dicari dan diurutkan sesuai abjad):
english.ChooseLocationRadio=Select location now (searchable and sorted alphabetically):
indonesian.SearchLabel=Cari negara, provinsi, atau kota:
english.SearchLabel=Search country, province, or city:
indonesian.CountryLabel=Negara:
english.CountryLabel=Country:
indonesian.ProvinceLabel=Provinsi / Wilayah:
english.ProvinceLabel=Province / Region:
indonesian.CityLabel=Kabupaten / Kota:
english.CityLabel=City / Regency:
indonesian.AutoIpRadio=Deteksi otomatis melalui IP saat pertama kali dijalankan
english.AutoIpRadio=Auto-detect via IP on first launch
indonesian.LocationSelectedPrefix=Lokasi dipilih:
english.LocationSelectedPrefix=Selected location:
indonesian.AutoIpSelectedText=Deteksi otomatis melalui IP saat pertama kali dijalankan
english.AutoIpSelectedText=Auto-detect via IP on first launch
indonesian.LocationNoMatch=Tidak ada lokasi yang cocok dengan kata kunci pencarian.
english.LocationNoMatch=No locations match your search query.

[Tasks]
Name: "autostart"; Description: "{cm:TaskAutoStart}"; Flags: checkedonce

[Files]
Source: "..\src\WaktuSholat.App\bin\Release\net48\WaktuSholat.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\WaktuSholat.App\bin\Release\net48\WaktuSholat.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\WaktuSholat.App\bin\Release\net48\*.exe.config"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "generated\locations.txt"; Flags: dontcopy

[Icons]
Name: "{group}\Pause For Prayer"; Filename: "{app}\WaktuSholat.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WaktuSholat"; ValueData: """{app}\WaktuSholat.exe"""; Flags: uninsdeletevalue; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "WaktuSholat"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\WaktuSholat.exe"; Description: "{cm:RunLaunchApp}"; Flags: nowait postinstall skipifsilent

[Code]
type
  TLocationEntry = record
    CountryCode: String;
    CountryNameId: String;
    CountryNameEn: String;
    Province: String;
    CityKey: String;
    CityName: String;
  end;

var
  LocationPage: TWizardPage;
  ChooseLocationRadio: TNewRadioButton;
  AutoIpRadio: TNewRadioButton;
  LocationSearchEdit: TNewEdit;
  CountryCombo: TNewComboBox;
  ProvinceCombo: TNewComboBox;
  CityCombo: TNewComboBox;
  LocationSelectedLabel: TNewStaticText;

  AllEntries: array of TLocationEntry;
  FilteredCountries: array of String;
  FilteredCountryNames: array of String;
  FilteredProvinces: array of String;
  FilteredCityKeys: array of String;
  FilteredCityNames: array of String;
  SearchTokens: TArrayOfString;

  SelectedCityKey: String;
  IsPopulating: Boolean;

function IsEnglishLang(): Boolean;
begin
  Result := CompareText(ActiveLanguage(), 'english') = 0;
end;

function ActiveCountryName(const Entry: TLocationEntry): String;
begin
  if IsEnglishLang() then
    Result := Entry.CountryNameEn
  else
    Result := Entry.CountryNameId;
end;

procedure CloseRunningApp();
var
  ResultCode: Integer;
  Attempts: Integer;
begin
  for Attempts := 1 to 10 do
  begin
    Exec(
      ExpandConstant('{sys}\taskkill.exe'),
      '/F /T /IM WaktuSholat.exe',
      '',
      SW_HIDE,
      ewWaitUntilTerminated,
      ResultCode);

    // Exit code 128 means no WaktuSholat.exe process is running.
    if (ResultCode = 128) and (not CheckForMutexes('Local\WaktuSholat_SingleInstance_Mutex')) then
    begin
      if Attempts > 1 then
        Sleep(250);
      Exit;
    end;

    Sleep(350);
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

function SplitSixFields(const Line: String; var Entry: TLocationEntry): Boolean;
var
  Rest: String;
  P: Integer;
  Fields: array[0..5] of String;
  Idx: Integer;
begin
  Result := False;
  Rest := Trim(Line);
  for Idx := 0 to 4 do
  begin
    P := Pos('|', Rest);
    if P <= 1 then
      Exit;
    Fields[Idx] := Trim(Copy(Rest, 1, P - 1));
    Rest := Copy(Rest, P + 1, Length(Rest) - P);
  end;
  Fields[5] := Trim(Rest);
  if (Fields[0] = '') or (Fields[1] = '') or (Fields[2] = '') or (Fields[3] = '') or (Fields[4] = '') or (Fields[5] = '') then
    Exit;

  Entry.CountryCode := Fields[0];
  Entry.CountryNameId := Fields[1];
  Entry.CountryNameEn := Fields[2];
  Entry.Province := Fields[3];
  Entry.CityKey := Fields[4];
  Entry.CityName := Fields[5];
  Result := True;
end;

procedure TokenizeQuery(const Query: String; var Tokens: TArrayOfString);
var
  Cleaned, Current: String;
  I, Count: Integer;
  Ch: Char;
begin
  Cleaned := AnsiLowercase(Trim(Query));
  SetArrayLength(Tokens, 0);
  if Cleaned = '' then
    Exit;

  SetArrayLength(Tokens, Length(Cleaned));
  Count := 0;
  Current := '';
  for I := 1 to Length(Cleaned) do
  begin
    Ch := Cleaned[I];
    if (Ch = ' ') or (Ch = #9) or (Ch = ',') then
    begin
      if Current <> '' then
      begin
        Tokens[Count] := Current;
        Count := Count + 1;
        Current := '';
      end;
    end
    else
      Current := Current + Ch;
  end;

  if Current <> '' then
  begin
    Tokens[Count] := Current;
    Count := Count + 1;
  end;

  SetArrayLength(Tokens, Count);
end;

function MatchesSearchTokens(const Entry: TLocationEntry; const Tokens: TArrayOfString): Boolean;
var
  Haystack: String;
  I: Integer;
begin
  Result := True;
  if GetArrayLength(Tokens) = 0 then
    Exit;

  Haystack := AnsiLowercase(
    Entry.CountryCode + ' ' + Entry.CountryNameId + ' ' + Entry.CountryNameEn + ' ' + Entry.Province + ' ' + Entry.CityName);
  for I := 0 to GetArrayLength(Tokens) - 1 do
  begin
    if Pos(Tokens[I], Haystack) <= 0 then
    begin
      Result := False;
      Exit;
    end;
  end;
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

procedure SortCountryPairs(var Codes, Names: array of String; Count: Integer);
var
  I, J: Integer;
  TmpCode, TmpName: String;
begin
  for I := 0 to Count - 2 do
  begin
    for J := I + 1 to Count - 1 do
    begin
      if CompareText(Names[I], Names[J]) > 0 then
      begin
        TmpCode := Codes[I];
        TmpName := Names[I];
        Codes[I] := Codes[J];
        Names[I] := Names[J];
        Codes[J] := TmpCode;
        Names[J] := TmpName;
      end;
    end;
  end;
end;

procedure LoadLocationsData();
var
  RawLines: TArrayOfString;
  I, ValidCount: Integer;
  Entry: TLocationEntry;
begin
  ExtractTemporaryFile('locations.txt');
  if not LoadStringsFromFile(ExpandConstant('{tmp}\locations.txt'), RawLines) then
  begin
    SetArrayLength(AllEntries, 0);
    Exit;
  end;

  SetArrayLength(AllEntries, GetArrayLength(RawLines));
  ValidCount := 0;

  for I := 0 to GetArrayLength(RawLines) - 1 do
  begin
    if SplitSixFields(RawLines[I], Entry) then
    begin
      AllEntries[ValidCount] := Entry;
      ValidCount := ValidCount + 1;
    end;
  end;

  SetArrayLength(AllEntries, ValidCount);
end;

procedure UpdateLocationSummary();
var
  CountryName, ProvinceName, SelectedSummaryText: String;
  CIdx, PIdx, CityIdx: Integer;
begin
  if AutoIpRadio.Checked then
  begin
    SelectedCityKey := '';
    LocationSelectedLabel.Caption := ExpandConstant('{cm:LocationSelectedPrefix}') + ' ' + ExpandConstant('{cm:AutoIpSelectedText}');
  end
  else
  begin
    CIdx := CountryCombo.ItemIndex;
    PIdx := ProvinceCombo.ItemIndex;
    CityIdx := CityCombo.ItemIndex;
    if (CIdx >= 0) and (PIdx >= 0) and (CityIdx >= 0) then
    begin
      CountryName := FilteredCountryNames[CIdx];
      ProvinceName := FilteredProvinces[PIdx];
      SelectedCityKey := FilteredCityKeys[CityIdx];
      SelectedSummaryText := FilteredCityNames[CityIdx] + ', ' + ProvinceName + ', ' + CountryName;
      LocationSelectedLabel.Caption := ExpandConstant('{cm:LocationSelectedPrefix}') + ' ' + SelectedSummaryText;
    end
    else
    begin
      SelectedCityKey := '';
      LocationSelectedLabel.Caption := ExpandConstant('{cm:LocationNoMatch}');
    end;
  end;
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
    if MatchesSearchTokens(AllEntries[I], SearchTokens) and
       (CompareText(AllEntries[I].CountryCode, CountryCode) = 0) and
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
    if MatchesSearchTokens(AllEntries[I], SearchTokens) and
       (CompareText(AllEntries[I].CountryCode, CountryCode) = 0) then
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

procedure RebuildFilteredCountries(const Query, PreferredCountry, PreferredProvince, PreferredCityKey: String);
var
  I, Count, TargetIdx: Integer;
  ChosenCountry: String;
begin
  TokenizeQuery(Query, SearchTokens);

  SetArrayLength(FilteredCountries, GetArrayLength(AllEntries));
  SetArrayLength(FilteredCountryNames, GetArrayLength(AllEntries));
  Count := 0;

  for I := 0 to GetArrayLength(AllEntries) - 1 do
  begin
    if MatchesSearchTokens(AllEntries[I], SearchTokens) then
    begin
      if IndexOfString(FilteredCountries, Count, AllEntries[I].CountryCode) < 0 then
      begin
        FilteredCountries[Count] := AllEntries[I].CountryCode;
        FilteredCountryNames[Count] := ActiveCountryName(AllEntries[I]);
        Count := Count + 1;
      end;
    end;
  end;

  SetArrayLength(FilteredCountries, Count);
  SetArrayLength(FilteredCountryNames, Count);
  if Count > 1 then
    SortCountryPairs(FilteredCountries, FilteredCountryNames, Count);

  CountryCombo.Items.Clear;
  TargetIdx := 0;
  for I := 0 to Count - 1 do
  begin
    CountryCombo.Items.Add(FilteredCountryNames[I]);
    if (PreferredCountry <> '') and (CompareText(FilteredCountries[I], PreferredCountry) = 0) then
      TargetIdx := I;
  end;

  if Count > 0 then
  begin
    CountryCombo.ItemIndex := TargetIdx;
    ChosenCountry := FilteredCountries[TargetIdx];
    PopulateProvinceCombo(ChosenCountry, PreferredProvince, PreferredCityKey);
  end
  else
  begin
    CountryCombo.ItemIndex := -1;
    ProvinceCombo.Items.Clear;
    ProvinceCombo.ItemIndex := -1;
    SetArrayLength(FilteredProvinces, 0);
    CityCombo.Items.Clear;
    CityCombo.ItemIndex := -1;
    SetArrayLength(FilteredCityKeys, 0);
    SetArrayLength(FilteredCityNames, 0);
  end;
end;

procedure SyncComboEnabledState();
var
  ManualMode: Boolean;
begin
  ManualMode := ChooseLocationRadio.Checked;
  LocationSearchEdit.Enabled := ManualMode;
  CountryCombo.Enabled := ManualMode;
  ProvinceCombo.Enabled := ManualMode;
  CityCombo.Enabled := ManualMode;
end;

procedure OnSearchEditChange(Sender: TObject);
var
  Query: String;
  PrefCountry, PrefProv, PrefCity: String;
begin
  if IsPopulating then
    Exit;

  IsPopulating := True;
  try
    Query := Trim(LocationSearchEdit.Text);
    if Query = '' then
    begin
      PrefCountry := 'ID';
      PrefProv := 'DKI Jakarta';
      PrefCity := '1301';
    end
    else
    begin
      PrefCountry := '';
      PrefProv := '';
      PrefCity := '';
    end;
    RebuildFilteredCountries(Query, PrefCountry, PrefProv, PrefCity);
    UpdateLocationSummary();
  finally
    IsPopulating := False;
  end;
end;

procedure OnCountryComboChange(Sender: TObject);
var
  Idx: Integer;
  Code, PrefProv, PrefCity: String;
begin
  if IsPopulating then
    Exit;

  Idx := CountryCombo.ItemIndex;
  if (Idx < 0) or (Idx >= GetArrayLength(FilteredCountries)) then
    Exit;

  IsPopulating := True;
  try
    Code := FilteredCountries[Idx];
    if (Trim(LocationSearchEdit.Text) = '') and (CompareText(Code, 'ID') = 0) then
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
    PopulateCityCombo(FilteredCountries[CIdx], FilteredProvinces[PIdx], '');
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
  SearchLabel, CountryLabel, ProvinceLabel, CityLabel: TNewStaticText;
  FieldLeft, FieldWidth, HalfWidth, Gutter: Integer;
begin
  LoadLocationsData();

  LocationPage := CreateCustomPage(
    wpSelectTasks,
    ExpandConstant('{cm:LocationPageTitle}'),
    ExpandConstant('{cm:LocationPageSubTitle}'));

  ChooseLocationRadio := TNewRadioButton.Create(LocationPage);
  ChooseLocationRadio.Parent := LocationPage.Surface;
  ChooseLocationRadio.Left := 0;
  ChooseLocationRadio.Top := 0;
  ChooseLocationRadio.Width := LocationPage.SurfaceWidth;
  ChooseLocationRadio.Caption := ExpandConstant('{cm:ChooseLocationRadio}');
  ChooseLocationRadio.Checked := True;
  ChooseLocationRadio.OnClick := @OnLocationModeClick;

  FieldLeft := ScaleX(18);
  FieldWidth := LocationPage.SurfaceWidth - FieldLeft;
  Gutter := ScaleX(10);
  HalfWidth := (FieldWidth - Gutter) div 2;

  SearchLabel := TNewStaticText.Create(LocationPage);
  SearchLabel.Parent := LocationPage.Surface;
  SearchLabel.Left := FieldLeft;
  SearchLabel.Top := ChooseLocationRadio.Top + ChooseLocationRadio.Height + ScaleY(8);
  SearchLabel.Caption := ExpandConstant('{cm:SearchLabel}');

  LocationSearchEdit := TNewEdit.Create(LocationPage);
  LocationSearchEdit.Parent := LocationPage.Surface;
  LocationSearchEdit.Left := FieldLeft;
  LocationSearchEdit.Top := SearchLabel.Top + SearchLabel.Height + ScaleY(2);
  LocationSearchEdit.Width := FieldWidth;
  LocationSearchEdit.OnChange := @OnSearchEditChange;

  CountryLabel := TNewStaticText.Create(LocationPage);
  CountryLabel.Parent := LocationPage.Surface;
  CountryLabel.Left := FieldLeft;
  CountryLabel.Top := LocationSearchEdit.Top + LocationSearchEdit.Height + ScaleY(8);
  CountryLabel.Caption := ExpandConstant('{cm:CountryLabel}');

  CountryCombo := TNewComboBox.Create(LocationPage);
  CountryCombo.Parent := LocationPage.Surface;
  CountryCombo.Left := FieldLeft;
  CountryCombo.Top := CountryLabel.Top + CountryLabel.Height + ScaleY(2);
  CountryCombo.Width := HalfWidth;
  CountryCombo.Style := csDropDownList;
  CountryCombo.OnChange := @OnCountryComboChange;

  ProvinceLabel := TNewStaticText.Create(LocationPage);
  ProvinceLabel.Parent := LocationPage.Surface;
  ProvinceLabel.Left := FieldLeft + HalfWidth + Gutter;
  ProvinceLabel.Top := CountryLabel.Top;
  ProvinceLabel.Caption := ExpandConstant('{cm:ProvinceLabel}');

  ProvinceCombo := TNewComboBox.Create(LocationPage);
  ProvinceCombo.Parent := LocationPage.Surface;
  ProvinceCombo.Left := ProvinceLabel.Left;
  ProvinceCombo.Top := CountryCombo.Top;
  ProvinceCombo.Width := FieldWidth - HalfWidth - Gutter;
  ProvinceCombo.Style := csDropDownList;
  ProvinceCombo.OnChange := @OnProvinceComboChange;

  CityLabel := TNewStaticText.Create(LocationPage);
  CityLabel.Parent := LocationPage.Surface;
  CityLabel.Left := FieldLeft;
  CityLabel.Top := CountryCombo.Top + CountryCombo.Height + ScaleY(8);
  CityLabel.Caption := ExpandConstant('{cm:CityLabel}');

  CityCombo := TNewComboBox.Create(LocationPage);
  CityCombo.Parent := LocationPage.Surface;
  CityCombo.Left := FieldLeft;
  CityCombo.Top := CityLabel.Top + CityLabel.Height + ScaleY(2);
  CityCombo.Width := FieldWidth;
  CityCombo.Style := csDropDownList;
  CityCombo.OnChange := @OnCityComboChange;

  AutoIpRadio := TNewRadioButton.Create(LocationPage);
  AutoIpRadio.Parent := LocationPage.Surface;
  AutoIpRadio.Left := 0;
  AutoIpRadio.Top := CityCombo.Top + CityCombo.Height + ScaleY(10);
  AutoIpRadio.Width := LocationPage.SurfaceWidth;
  AutoIpRadio.Caption := ExpandConstant('{cm:AutoIpRadio}');
  AutoIpRadio.OnClick := @OnLocationModeClick;

  LocationSelectedLabel := TNewStaticText.Create(LocationPage);
  LocationSelectedLabel.Parent := LocationPage.Surface;
  LocationSelectedLabel.Left := 0;
  LocationSelectedLabel.Top := AutoIpRadio.Top + AutoIpRadio.Height + ScaleY(8);
  LocationSelectedLabel.Width := LocationPage.SurfaceWidth;

  IsPopulating := True;
  try
    RebuildFilteredCountries('', 'ID', 'DKI Jakarta', '1301');
    SyncComboEnabledState();
    UpdateLocationSummary();
  finally
    IsPopulating := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningApp();
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  LangCode, Params: String;
begin
  if CurStep = ssInstall then
    CloseRunningApp();

  if (CurStep = ssPostInstall) and (not WizardSilent()) then
  begin
    LangCode := 'id';
    if IsEnglishLang() then
      LangCode := 'en';

    if ChooseLocationRadio.Checked and (SelectedCityKey <> '') then
      Params := '--set-lang ' + LangCode + ' --set-city ' + SelectedCityKey
    else
      Params := '--set-lang ' + LangCode + ' --set-auto-ip';

    Exec(
      ExpandConstant('{app}\WaktuSholat.exe'),
      Params,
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
