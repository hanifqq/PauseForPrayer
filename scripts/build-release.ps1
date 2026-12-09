[CmdletBinding()]
param(
    [switch]$ForceRestore,
    [string]$Version = '1.5.0',
    [string]$DownloadBaseUrl = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    function Resolve-Tool {
        param(
            [Parameter(Mandatory = $true)]
            [string]$Name,
            [Parameter(Mandatory = $true)]
            [string[]]$CandidatePaths
        )

        $fromPath = Get-Command $Name -ErrorAction SilentlyContinue
        if ($fromPath -and $fromPath.Source) {
            return $fromPath.Source
        }

        foreach ($candidate in $CandidatePaths) {
            if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path -LiteralPath $candidate)) {
                return $candidate
            }
        }

        throw "Required tool '$Name' was not found on PATH or in known install locations."
    }

    function Invoke-DotnetStep {
        param(
            [Parameter(Mandatory = $true)]
            [string]$DotnetPath,
            [Parameter(Mandatory = $true)]
            [string]$Command,
            [Parameter(Mandatory = $true)]
            [string]$ProjectPath,
            [Parameter(Mandatory = $true)]
            [string]$AssetsFile,
            [string[]]$ExtraArgs = @()
        )

        $useNoRestore = (-not $ForceRestore) -and (Test-Path -LiteralPath $AssetsFile)
        $args = @($Command, $ProjectPath, '-c', 'Release') + $ExtraArgs
        if ($useNoRestore) {
            $args += '--no-restore'
        }

        Write-Host "Running: $DotnetPath $($args -join ' ')"
        & $DotnetPath @args
        if ($LASTEXITCODE -ne 0) {
            if ($useNoRestore) {
                # Retry with restore in case cached assets are incomplete for Release.
                $retryArgs = @($Command, $ProjectPath, '-c', 'Release') + $ExtraArgs
                Write-Host "Retrying with restore: $DotnetPath $($retryArgs -join ' ')"
                & $DotnetPath @retryArgs
                if ($LASTEXITCODE -ne 0) {
                    throw "dotnet $Command failed with exit code $LASTEXITCODE."
                }
            }
            else {
                throw "dotnet $Command failed with exit code $LASTEXITCODE."
            }
        }
    }

    $dotnetCandidates = @()
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $dotnetCandidates += (Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe')
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $dotnetCandidates += (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe')
    }
    $dotnet = Resolve-Tool -Name 'dotnet' -CandidatePaths $dotnetCandidates

    $isccCandidates = @()
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $isccCandidates += (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    }
    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    if (-not [string]::IsNullOrWhiteSpace($programFilesX86)) {
        $isccCandidates += (Join-Path $programFilesX86 'Inno Setup 6\ISCC.exe')
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $isccCandidates += (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    }
    $iscc = Resolve-Tool -Name 'ISCC.exe' -CandidatePaths $isccCandidates

    $testProject = 'tests\WaktuSholat.Core.Tests\WaktuSholat.Core.Tests.csproj'
    $testAssets = 'tests\WaktuSholat.Core.Tests\obj\project.assets.json'
    Invoke-DotnetStep -DotnetPath $dotnet -Command 'test' -ProjectPath $testProject -AssetsFile $testAssets

    $appProject = 'src\WaktuSholat.App\WaktuSholat.App.csproj'
    $appAssets = 'src\WaktuSholat.App\obj\project.assets.json'
    Invoke-DotnetStep -DotnetPath $dotnet -Command 'build' -ProjectPath $appProject -AssetsFile $appAssets -ExtraArgs @("-p:Version=$Version")

    $idCitiesPath = Join-Path $repoRoot 'src\WaktuSholat.Core\Data\indonesian-cities.json'
    $worldCitiesPath = Join-Path $repoRoot 'src\WaktuSholat.Core\Data\world-cities.json'
    $generatedDir = Join-Path $repoRoot 'installer\generated'
    New-Item -ItemType Directory -Path $generatedDir -Force | Out-Null
    $locationsTxtPath = Join-Path $generatedDir 'locations.txt'

    $countryNamesId = @{
        'ID' = 'Indonesia'
        'AE' = 'Uni Emirat Arab'
        'AU' = 'Australia'
        'BN' = 'Brunei Darussalam'
        'DE' = 'Jerman'
        'EG' = 'Mesir'
        'GB' = 'Inggris'
        'JP' = 'Jepang'
        'KR' = 'Korea Selatan'
        'MY' = 'Malaysia'
        'NL' = 'Belanda'
        'SA' = 'Arab Saudi'
        'SG' = 'Singapura'
        'TR' = 'Turki'
        'US' = 'Amerika Serikat'
    }

    $countryNamesEn = @{
        'ID' = 'Indonesia'
        'AE' = 'United Arab Emirates'
        'AU' = 'Australia'
        'BN' = 'Brunei Darussalam'
        'DE' = 'Germany'
        'EG' = 'Egypt'
        'GB' = 'United Kingdom'
        'JP' = 'Japan'
        'KR' = 'South Korea'
        'MY' = 'Malaysia'
        'NL' = 'Netherlands'
        'SA' = 'Saudi Arabia'
        'SG' = 'Singapore'
        'TR' = 'Turkey'
        'US' = 'United States'
    }

    $idCities = Get-Content -LiteralPath $idCitiesPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $worldCities = Get-Content -LiteralPath $worldCitiesPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $allRows = New-Object System.Collections.Generic.List[object]

    foreach ($c in $idCities) {
        $allRows.Add([pscustomobject]@{
            CountryCode   = 'ID'
            CountryNameId = 'Indonesia'
            CountryNameEn = 'Indonesia'
            Province      = $c.Province
            CityKey       = $c.CityId
            CityName      = $c.Name
        })
    }
    foreach ($c in $worldCities) {
        $cc = ([string]$c.CountryCode).Trim().ToUpperInvariant()
        $cnId = if ($countryNamesId.ContainsKey($cc)) { $countryNamesId[$cc] } else { $cc }
        $cnEn = if ($countryNamesEn.ContainsKey($cc)) { $countryNamesEn[$cc] } else { $cc }
        $prov = if ([string]::IsNullOrWhiteSpace($c.Province)) { $c.Name } else { $c.Province }
        $allRows.Add([pscustomobject]@{
            CountryCode   = $cc
            CountryNameId = $cnId
            CountryNameEn = $cnEn
            Province      = $prov
            CityKey       = $c.CityId
            CityName      = $c.Name
        })
    }

    $sortedRows = $allRows | Sort-Object CountryNameId, Province, CityName
    $locationLines = foreach ($row in $sortedRows) {
        "{0}|{1}|{2}|{3}|{4}|{5}" -f $row.CountryCode, $row.CountryNameId, $row.CountryNameEn, $row.Province, $row.CityKey, $row.CityName
    }
    [System.IO.File]::WriteAllLines($locationsTxtPath, [string[]]$locationLines, (New-Object System.Text.UTF8Encoding($false)))

    $issPath = 'installer\WaktuSholat.iss'
    $versionDefine = "/DAppVersion=$Version"
    Write-Host "Running: $iscc $versionDefine $issPath"
    & $iscc $versionDefine $issPath
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC.exe failed with exit code $LASTEXITCODE."
    }

    $appExePath = Join-Path $repoRoot 'src\WaktuSholat.App\bin\Release\net48\WaktuSholat.exe'
    $coreDllPath = Join-Path $repoRoot 'src\WaktuSholat.App\bin\Release\net48\WaktuSholat.Core.dll'
    $setupExePath = Join-Path $repoRoot 'dist\WaktuSholat-Setup.exe'

    foreach ($artifact in @($appExePath, $coreDllPath, $setupExePath)) {
        if (-not (Test-Path -LiteralPath $artifact)) {
            throw "Expected build artifact not found: $artifact"
        }
    }

    Write-Host ''
    Write-Host 'Build artifact sizes:'
    foreach ($artifact in @($appExePath, $coreDllPath, $setupExePath)) {
        $info = Get-Item -LiteralPath $artifact
        $kb = [Math]::Round($info.Length / 1KB, 2)
        $mb = [Math]::Round($info.Length / 1MB, 3)
        Write-Host ("  {0}: {1} bytes ({2} KB, {3} MB)" -f $info.Name, $info.Length, $kb, $mb)
    }

    $setupSize = (Get-Item -LiteralPath $setupExePath).Length
    $maxSetupBytes = 3 * 1024 * 1024
    if ($setupSize -ge $maxSetupBytes) {
        throw ("Installer size ({0} bytes) exceeds the 3 MB limit ({1} bytes)." -f $setupSize, $maxSetupBytes)
    }

    $sha256 = (Get-FileHash -LiteralPath $setupExePath -Algorithm SHA256).Hash.ToUpperInvariant()
    $shaFilePath = Join-Path $repoRoot 'dist\WaktuSholat-Setup.exe.sha256'
    [System.IO.File]::WriteAllText($shaFilePath, "$sha256  WaktuSholat-Setup.exe`n", (New-Object System.Text.UTF8Encoding($false)))

    $trimmedBaseUrl = $DownloadBaseUrl.Trim().TrimEnd('/')
    $downloadUrl = if ([string]::IsNullOrWhiteSpace($trimmedBaseUrl)) {
        "https://github.com/hanifqq/PauseForPrayer/releases/download/v$Version/WaktuSholat-Setup.exe"
    }
    else {
        "$trimmedBaseUrl/WaktuSholat-Setup.exe"
    }

    $manifestObject = [ordered]@{
        version     = $Version
        downloadUrl = $downloadUrl
        sha256      = $sha256
        notes       = "Pause For Prayer v$Version"
    }
    $manifestJson = ($manifestObject | ConvertTo-Json -Depth 2)
    $manifestPath = Join-Path $repoRoot 'dist\latest.json'
    [System.IO.File]::WriteAllText($manifestPath, "$manifestJson`n", (New-Object System.Text.UTF8Encoding($false)))

    Write-Host ''
    Write-Host "Release build and installer verified: $setupExePath (SHA-256: $sha256)"
}
finally {
    Pop-Location
}
