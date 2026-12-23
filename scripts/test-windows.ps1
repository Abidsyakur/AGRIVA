[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$solutionPath = Join-Path $repoRoot 'AGRIVA.sln'
$appPackagesConfig = Join-Path $repoRoot 'packages.config'
$testProjectPath = Join-Path $repoRoot 'AGRIVA.Tests\AGRIVA.Tests.csproj'
$nugetPath = Join-Path $repoRoot 'nuget.exe'
$packagesDirectory = Join-Path $repoRoot 'packages'
$resultsDirectory = Join-Path $repoRoot 'TestResults'
$buildLog = Join-Path $resultsDirectory 'AGRIVA-build-test.log'
$trxPath = Join-Path $resultsDirectory 'AGRIVA-Phase2.4.trx'

function Invoke-LoggedCommand {
    param(
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [Parameter(Mandatory = $true)][string]$Description
    )

    Write-Host ("`n> " + $Description) -ForegroundColor Cyan
    Write-Host ("> " + $Executable + ' ' + ($Arguments -join ' ')) -ForegroundColor DarkCyan
    & $Executable @Arguments 2>&1 | Tee-Object -FilePath $buildLog -Append
    if ($LASTEXITCODE -ne 0) {
        throw "$Description gagal dengan exit code $LASTEXITCODE. Lihat $buildLog."
    }
}

try {
    if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
        throw 'AGRIVA menargetkan Windows Forms .NET Framework 4.8. Jalankan skrip ini pada Windows.'
    }

    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnetCommand) {
        throw 'dotnet CLI tidak ditemukan. Instal .NET SDK lalu buka ulang terminal VS Code.'
    }

    if (-not (Test-Path $nugetPath)) {
        throw "nuget.exe tidak ditemukan: $nugetPath"
    }
    if (-not (Test-Path $solutionPath)) {
        throw "Solution tidak ditemukan: $solutionPath"
    }
    if (-not (Test-Path $appPackagesConfig)) {
        throw "packages.config aplikasi tidak ditemukan: $appPackagesConfig"
    }
    if (-not (Test-Path $testProjectPath)) {
        throw "Test project tidak ditemukan: $testProjectPath"
    }

    $programFilesX86 = ${env:ProgramFiles(x86)}
    if ([string]::IsNullOrWhiteSpace($programFilesX86)) {
        $programFilesX86 = $env:ProgramFiles
    }
    $referenceAssemblies = Join-Path $programFilesX86 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
    if (-not (Test-Path $referenceAssemblies)) {
        throw 'Targeting Pack .NET Framework 4.8 tidak ditemukan. Instal .NET Framework 4.8 Developer Pack, lalu ulangi.'
    }

    New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null
    if (Test-Path $buildLog) { Remove-Item $buildLog -Force }
    if (Test-Path $trxPath) { Remove-Item $trxPath -Force }

    Push-Location $repoRoot
    try {
        Invoke-LoggedCommand -Executable $nugetPath -Arguments @(
            'restore', $appPackagesConfig,
            '-PackagesDirectory', $packagesDirectory,
            '-NonInteractive'
        ) -Description 'Restore NuGet packages.config untuk aplikasi WinForms'

        Invoke-LoggedCommand -Executable $dotnetCommand.Source -Arguments @(
            'restore', $testProjectPath, '--verbosity', 'minimal'
        ) -Description 'Restore PackageReference untuk proyek MSTest'

        Invoke-LoggedCommand -Executable $dotnetCommand.Source -Arguments @(
            'build', $solutionPath,
            '--configuration', $Configuration,
            '--no-restore', '--verbosity', 'minimal'
        ) -Description 'Build solution AGRIVA'

        Invoke-LoggedCommand -Executable $dotnetCommand.Source -Arguments @(
            'test', $testProjectPath,
            '--configuration', $Configuration,
            '--no-build', '--no-restore',
            '--logger', 'trx;LogFileName=AGRIVA-Phase2.4.trx',
            '--results-directory', $resultsDirectory
        ) -Description 'Jalankan MSTest AGRIVA'

        if (-not (Test-Path $trxPath)) {
            throw "MSTest selesai tetapi file TRX tidak ditemukan: $trxPath"
        }

        Write-Host "`nBuild dan test selesai. Log: $buildLog" -ForegroundColor Green
        Write-Host "Hasil MSTest: $trxPath" -ForegroundColor Green
    }
    finally {
        Pop-Location
    }
}
catch {
    Write-Host $_ -ForegroundColor Red
    exit 1
}
