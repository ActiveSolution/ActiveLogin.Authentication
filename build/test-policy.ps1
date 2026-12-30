<#
.SYNOPSIS
    Checks the risk levels in .github/agentic-policy.json against the files in the repository.

.DESCRIPTION
    A list of paths goes stale when code moves. This fails when:
    - the policy is not valid,
    - a path matches no file, so what it protected has moved or been removed,
    - a file under src uses security-sensitive code, but does not have high risk,
    - an example below no longer gets the expected level.

    build/verify.ps1 runs it at every level. It needs git, but no build.

.EXAMPLE
    pwsh ./build/test-policy.ps1
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$policyFile = '.github/agentic-policy.json'
$levels = @('low', 'medium', 'high')

# Certificates and TLS, data protection, cookies, antiforgery, redirects and signing with a secret.
$sensitiveCode = 'SslProtocols|CertificateCustomValidation|RemoteCertificateValidation|X509|IDataProtect|IDataSerializer|\b(Unp|P)rotect\(|' +
    'CookieOptions|CookieBuilder|Cookies\.|Antiforgery|IsLocalUrl|HMAC|RandomNumberGenerator'

# Most of these files do not exist. They show what a new file would get.
$examples = [ordered]@{
    'src/ActiveLogin.Authentication.BankId.Core/BankIdBuilder.cs'                  = 'high'
    'src/ActiveLogin.Authentication.BankId.Core/CertificateValidation/New.cs'      = 'high'
    'src/ActiveLogin.Authentication.BankId.Core/Flow/New.cs'                       = 'high'
    'src/ActiveLogin.Authentication.BankId.Api/Models/Requirement.cs'              = 'high'
    'src/ActiveLogin.Authentication.BankId.Api/Models/New.cs'                      = 'medium'
    'src/ActiveLogin.Authentication.BankId.AspNetCore/Client/activelogin-main.ts'  = 'high'
    'src/ActiveLogin.Authentication.BankId.AspNetCore/DataProtection/Deep/New.cs'  = 'high'
    'src/ActiveLogin.Authentication.BankId.AspNetCore/Resources/New.resx'          = 'medium'
    'src/ActiveLogin.Authentication.BankId.New/New.cs'                             = 'medium'
    'src/ActiveLogin.Authentication.BankId.New/New.csproj'                         = 'high'
    'src/ActiveLogin.Authentication.BankId.Api/CompatibilitySuppressions.xml'      = 'high'
    'samples/Standalone.MvcSample/Program.cs'                                      = 'low'
    'samples/Standalone.MvcSample/Standalone.MvcSample.csproj'                     = 'high'
    'test/New.Test/New_Tests.cs'                                                   = 'low'
    'test/New.Test/AGENTS.md'                                                      = 'high'
    'docs/articles/bankid.md'                                                      = 'low'
    'docs/context/guardrails.md'                                                   = 'high'
    '.github/agentic-policy.json'                                                  = 'high'
    '.github/workflows/new.yml'                                                    = 'high'
    'build/new.ps1'                                                                = 'high'
    'NuGet.Config'                                                                 = 'high'
    'README.md'                                                                    = 'medium'
}

function ConvertTo-Pattern([string] $Path) {
    $pattern = [regex]::Escape($Path).Replace('\*\*/', '(.*/)?').Replace('\*\*', '.*').Replace('\*', '[^/]*')
    return "^$pattern$"
}

function Get-RiskLevel([string] $File) {
    $matching = @($rules | Where-Object { $File -match $_.Pattern } | ForEach-Object { $levels.IndexOf($_.Level) })
    if ($matching.Count -eq 0) {
        return $policy.default
    }

    return $levels[($matching | Measure-Object -Maximum).Maximum]
}

Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $policy = (Get-Content $policyFile -Raw | ConvertFrom-Json).risk
    $problems = [System.Collections.Generic.List[string]]::new()

    if ($policy.default -cnotin $levels) {
        $problems.Add("The default level '$($policy.default)' is not one of: $($levels -join ', ').")
    }

    $rules = foreach ($floor in $policy.floors) {
        if ($floor.level -cnotin $levels) {
            $problems.Add("The level '$($floor.level)' is not one of: $($levels -join ', ').")
            continue
        }
        if (-not $floor.reason) {
            $problems.Add("A group with the level '$($floor.level)' has no reason.")
        }

        $mayBeMissing = $floor.PSObject.Properties.Name -contains 'mayBeMissing' -and $floor.mayBeMissing
        foreach ($path in $floor.paths) {
            # Everything else that some tools allow in paths would silently match nothing.
            if ($path -notmatch '^[\w.*-]+(/[\w.*-]+)*$') {
                $problems.Add("The path '$path' may only have letters, digits, '.', '-', '_', '*' and '/' between folders.")
            }
            [pscustomobject]@{ Path = $path; Level = $floor.level; Pattern = ConvertTo-Pattern $path; MayBeMissing = $mayBeMissing }
        }
    }

    # New files count before they are committed.
    $files = @(& git -c core.quotePath=false ls-files --cached --others --exclude-standard | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf })
    if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) {
        throw 'Could not list the files with git.'
    }

    foreach ($rule in $rules | Where-Object { -not $_.MayBeMissing }) {
        if (-not ($files -match $rule.Pattern)) {
            $problems.Add("The path '$($rule.Path)' matches no file. If the code has moved, the policy must follow it.")
        }
    }

    $sensitive = @($files | Where-Object { $_ -match '^src/.*\.(cs|ts|cshtml)$' } | Where-Object { Select-String -LiteralPath $_ -Pattern $sensitiveCode -Quiet })
    if ($sensitive.Count -eq 0) {
        $problems.Add('Found no security-sensitive code under src, so the search itself must be wrong.')
    }
    foreach ($file in $sensitive) {
        $level = Get-RiskLevel $file
        if ($level -ne 'high') {
            $problems.Add("$file uses security-sensitive code but has the level '$level'. Put the code in a folder that has high risk, or ask a maintainer to add the path to the policy.")
        }
    }

    foreach ($file in $examples.Keys) {
        $level = Get-RiskLevel $file
        if ($level -ne $examples[$file]) {
            $problems.Add("$file should have the level '$($examples[$file])' but has '$level'.")
        }
    }

    if ($problems.Count -gt 0) {
        throw "$policyFile has $($problems.Count) problem(s):`n- $($problems -join "`n- ")"
    }

    $summary = ($files | Group-Object { Get-RiskLevel $_ } | ForEach-Object { "$($_.Count) $($_.Name)" }) -join ', '
    Write-Host "The risk policy covers $($files.Count) files: $summary. All $($sensitive.Count) files with security-sensitive code have high risk."
}
finally {
    Pop-Location
}
