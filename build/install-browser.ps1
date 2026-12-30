<#
.SYNOPSIS
    Prepares a Linux machine for the browser tests, such as a dev container or a build agent.

.DESCRIPTION
    Installs the browser and the system packages it needs. Asks for root through sudo.
    Not needed on Windows and macOS, where the tests download the browser themselves the first time.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Playwright decides which browser version it needs, so the project has to be built first.
$project = Join-Path (Split-Path $PSScriptRoot -Parent) 'test/ActiveLogin.Authentication.BankId.Browser.Test'
& dotnet build $project --configuration Release --verbosity quiet --nologo
if ($LASTEXITCODE -ne 0) {
    throw "'dotnet build' failed with exit code $LASTEXITCODE."
}

& pwsh -NoProfile -File (Join-Path $project 'bin/Release/net10.0/playwright.ps1') install --with-deps --only-shell --no-progress chromium
if ($LASTEXITCODE -ne 0) {
    throw "Could not install the browser. 'playwright install' failed with exit code $LASTEXITCODE."
}
