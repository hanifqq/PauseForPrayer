[CmdletBinding()]
param(
    [switch]$ForceRestore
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
            [string]$AssetsFile
        )

        $useNoRestore = (-not $ForceRestore) -and (Test-Path -LiteralPath $AssetsFile)
        $args = @($Command, $ProjectPath, '-c', 'Release')
        if ($useNoRestore) {
            $args += '--no-restore'
        }

        Write-Host "Running: $DotnetPath $($args -join ' ')"
        & $DotnetPath @args
        if ($LASTEXITCODE -ne 0) {
            if ($useNoRestore) {
                # Retry with restore in case cached assets are incomplete for Release.
                $retryArgs = @($Command, $ProjectPath, '-c', 'Release')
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
    Invoke-DotnetStep -DotnetPath $dotnet -Command 'build' -ProjectPath $appProject -AssetsFile $appAssets

    $citiesJsonPath = Join-Path $repoRoot 'src\WaktuSholat.Core\Data\indonesian-cities.json'
    $generatedDir = Join-Path $repoRoot 'installer\generated'
    New-Item -ItemType Directory -Path $generatedDir -Force | Out-Null
    $citiesTxtPath = Join-Path $generatedDir 'cities.txt'
    $cities = Get-Content -LiteralPath $citiesJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $sortedCities = $cities | Sort-Object @{ Expression = { if ($_.CityId -eq '1301') { 0 } else { 1 } } }, Name
    $cityLines = foreach ($c in $sortedCities) {
        if ([string]::IsNullOrWhiteSpace($c.Province)) {
            "{0}|{1}" -f $c.CityId, $c.Name
        }
        else {
            "{0}|{1}, {2}" -f $c.CityId, $c.Name, $c.Province
        }
    }
    [System.IO.File]::WriteAllLines($citiesTxtPath, [string[]]$cityLines, (New-Object System.Text.UTF8Encoding($false)))

    $issPath = 'installer\WaktuSholat.iss'
    Write-Host "Running: $iscc $issPath"
    & $iscc $issPath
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

    Write-Host ''
    Write-Host "Release build and installer verified: $setupExePath"
}
finally {
    Pop-Location
}
