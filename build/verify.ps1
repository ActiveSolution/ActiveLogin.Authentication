<#
.SYNOPSIS
    Verifies the repository. The same command for people, agents and CI.

.DESCRIPTION
    Level 1: everything compiles, the unit tests pass and the risk policy is complete.
    Level 2: level 1, and no package breaks its public API compared with the last release.
    Level 3: level 2, and login, signing and payment work in a browser with simulated BankID.
             Downloads the browser the first time.

    Exits with 0 when every step passes, otherwise with 1.

.EXAMPLE
    pwsh ./build/verify.ps1

.EXAMPLE
    pwsh ./build/verify.ps1 -Level 1
#>
[CmdletBinding()]
param(
    [ValidateSet(1, 2, 3)]
    [int] $Level = 3,

    [ValidateSet('Release', 'Debug')]
    [string] $Configuration = 'Release'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$solution = 'ActiveLogin.Authentication.sln'
$results = [System.Collections.Generic.List[object]]::new()

function Invoke-Step([string] $Name, [scriptblock] $Action) {
    Write-Host "`n=== $Name ===" -ForegroundColor Cyan
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $problem = $null
    try {
        & $Action | Out-Host
    }
    catch {
        $problem = $_.Exception.Message
        Write-Host $problem -ForegroundColor Red
    }

    $results.Add([pscustomobject]@{
        Step    = $Name
        Result  = if ($problem) { 'FAILED' } else { 'Passed' }
        Seconds = [int] $timer.Elapsed.TotalSeconds
    })
}

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "'dotnet $($args[0])' failed with exit code $LASTEXITCODE."
    }
}

function Test-Failed {
    return @($results | Where-Object Result -eq 'FAILED').Count -gt 0
}

function Test-PublicApi {
    $projects = @(Get-ChildItem -Path src -Filter *.csproj -Recurse -Depth 1)
    if ($projects.Count -eq 0) {
        throw 'Found no packages under src.'
    }

    $output = Join-Path ([System.IO.Path]::GetTempPath()) "activelogin-verify-$([guid]::NewGuid())"
    $failed = @()
    try {
        foreach ($project in $projects) {
            # A project that turns validation off would otherwise pass without being checked.
            $json = & dotnet msbuild $project.FullName -getProperty:EnablePackageValidation -getProperty:PackageValidationBaselineVersion -getProperty:IsPackable
            if ($LASTEXITCODE -ne 0) {
                throw "Could not read the settings of $($project.BaseName)."
            }

            $settings = ($json | ConvertFrom-Json).Properties
            if ($settings.EnablePackageValidation -ne 'true' -or $settings.IsPackable -ne 'true' -or -not $settings.PackageValidationBaselineVersion) {
                Write-Host "$($project.BaseName): package validation is turned off." -ForegroundColor Red
                $failed += $project.BaseName
                continue
            }

            Write-Host "$($project.BaseName): comparing with $($settings.PackageValidationBaselineVersion)"
            & dotnet pack $project.FullName --configuration $Configuration --no-build --output $output --verbosity quiet --nologo | Out-Host
            if ($LASTEXITCODE -ne 0) {
                $failed += $project.BaseName
            }
        }
    }
    finally {
        if (Test-Path $output) {
            Remove-Item $output -Recurse -Force
        }
    }

    if ($failed) {
        throw "Failed for: $($failed -join ', ')."
    }
}

function Test-InBrowser {
    Invoke-DotNet test --project test/ActiveLogin.Authentication.BankId.Browser.Test/ActiveLogin.Authentication.BankId.Browser.Test.csproj --configuration $Configuration --no-build
}

Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    Invoke-Step 'Restore' { Invoke-DotNet restore $solution --verbosity quiet }

    if (-not (Test-Failed)) {
        Invoke-Step 'Build' { Invoke-DotNet build $solution --configuration $Configuration --no-restore --verbosity quiet --nologo }
    }

    # These do not depend on each other, so report all of them.
    if (-not (Test-Failed)) {
        # The quotes matter: PowerShell would otherwise split the argument at the colon.
        Invoke-Step 'Unit tests' { Invoke-DotNet test --solution $solution --configuration $Configuration --no-build '-p:SkipBrowserTests=true' }
        if ($Level -ge 2) {
            Invoke-Step 'Public API' { Test-PublicApi }
        }
        if ($Level -ge 3) {
            Invoke-Step 'Browser tests' { Test-InBrowser }
        }
    }

    # Needs no build, so it always runs.
    Invoke-Step 'Risk policy' { & ./build/test-policy.ps1 }
}
finally {
    Pop-Location
}

$results | Format-Table -AutoSize | Out-Host
if (Test-Failed) {
    Write-Host "Verification at level $Level failed." -ForegroundColor Red
    exit 1
}

Write-Host "Verification at level $Level passed." -ForegroundColor Green
exit 0
