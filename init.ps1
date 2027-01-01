param([switch]$DryRun, [switch]$SkipWeb)
# Standard start/check entry point: restore -> build -> test (-> web tests).
# Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

# Runs one step. Prints "==> <name>" first. In -DryRun mode it only prints the command.
# A failing native command stops the script at this step with its exit code.
function Invoke-Step {
    param([string]$Name, [string]$Display, [scriptblock]$Action)
    Write-Host "==> $Name"
    if ($DryRun) {
        Write-Host "    would run: $Display"
        return
    }
    & $Action
    if ($LASTEXITCODE -ne 0) {
        Write-Error -Message "Step failed: $Name (exit code $LASTEXITCODE)" -ErrorAction Continue
        exit $LASTEXITCODE
    }
}

Invoke-Step -Name 'restore tools' -Display 'dotnet tool restore' -Action { dotnet tool restore }
Invoke-Step -Name 'build' -Display 'dotnet build --nologo' -Action { dotnet build --nologo }
Invoke-Step -Name 'test' -Display 'dotnet test --nologo --no-build' -Action { dotnet test --nologo --no-build }

$hasWeb = Test-Path -LiteralPath (Join-Path $PSScriptRoot 'web/package.json')
if ($hasWeb -and -not $SkipWeb) {
    Invoke-Step -Name 'web install' -Display 'npm ci --prefix web' -Action { npm ci --prefix web }
    Invoke-Step -Name 'web test' -Display 'npm --prefix web run test' -Action { npm --prefix web run test }
}
elseif ($SkipWeb) {
    Write-Host '==> web skipped (-SkipWeb)'
}
else {
    Write-Host '==> web skipped (no web/package.json)'
}

Write-Host ''
Write-Host 'Run the app:'
Write-Host '  dotnet run --project src/Api          (API at http://localhost:5080)'
if ($hasWeb) {
    Write-Host '  npm --prefix web run dev              (web at http://localhost:5173)'
}

if ($DryRun) {
    Write-Host '==> user-secrets check skipped (-DryRun)'
    exit 0
}

# Reminder only: report which required user-secrets are missing, never print values.
$requiredKeys = @('Jwt:SigningKey', 'Seed:AdminPassword')
Write-Host '==> user-secrets check'
$previousPreference = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$listing = dotnet user-secrets list --project src/Api 2>$null
$listExit = $LASTEXITCODE
$ErrorActionPreference = $previousPreference

if ($listExit -ne 0) {
    Write-Host "    could not read user-secrets for src/Api (exit code $listExit)."
    Write-Host "    make sure these are set: $($requiredKeys -join ', ')"
    exit 0
}

$present = @()
foreach ($line in $listing) {
    if ("$line" -match '^\s*([^=\s]+)\s*=') {
        $present += $Matches[1]
    }
}
$missing = @($requiredKeys | Where-Object { $present -notcontains $_ })
if ($missing.Count -eq 0) {
    Write-Host '    all required user-secrets are set.'
}
else {
    foreach ($key in $missing) {
        Write-Host "    missing user-secret: $key"
        Write-Host "    set it with: dotnet user-secrets set `"$key`" `"<value>`" --project src/Api"
    }
}
exit 0
