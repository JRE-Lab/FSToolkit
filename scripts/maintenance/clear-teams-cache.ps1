<#
.SYNOPSIS
  Kill Teams and clear its cache folders to resolve login / sync issues.
.NOTES
  Handles both classic Teams and new Teams (Teams 2.0 / MS Teams Store app).
  Operates in the context of the logged-in user via explorer.exe's token (%LOCALAPPDATA%).
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    Write-Information 'Stopping Teams processes...' -InformationAction Continue
    Get-Process -Name 'Teams', 'ms-teams' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    # Translate an account name to its SID string, returning $null (not throwing) when
    # the name is unresolvable. NTAccount.Translate raises a terminating .NET exception
    # on failure that no ErrorActionPreference can trap, so contain it here and surface a
    # clear, actionable error instead of a cryptic hard failure.
    function Resolve-AccountSid {
        param([string]$Account)
        try {
            return (New-Object System.Security.Principal.NTAccount($Account)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            return $null
        }
    }

    # Resolve the target user's profile path — ProfileList lookup is more reliable than string concat
    if ($targetUser) {
        $who = $targetUser
        # Prefer a domain-qualified lookup for a bare name so a local SAM account of the
        # same name cannot shadow the intended domain user (LSA resolves local-first).
        $sid = $null
        if ($targetUser -notmatch '[\\@]' -and $env:USERDOMAIN -and $env:USERDOMAIN -ne $env:COMPUTERNAME) {
            $sid = Resolve-AccountSid "$($env:USERDOMAIN)\$targetUser"
        }
        if (-not $sid) { $sid = Resolve-AccountSid $targetUser }
        if (-not $sid) {
            throw "Could not resolve user '$targetUser' to a SID on $env:COMPUTERNAME. Verify the name (try DOMAIN\username)."
        }
    } else {
        # Fallback: clear for whoever is currently logged in
        $active = Get-CimInstance -ClassName Win32_ComputerSystem | Select-Object -ExpandProperty UserName
        if (-not $active) {
            throw 'No logged-in user and no UserName parameter supplied.'
        }
        $who = $active
        $sid = Resolve-AccountSid $active
        if (-not $sid) {
            throw "Could not resolve the logged-in user '$active' to a SID on $env:COMPUTERNAME."
        }
    }

    $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
    if (-not $profilePath) {
        throw "User '$who' (SID $sid) has no local profile on $env:COMPUTERNAME; nothing to clear."
    }

    Write-Information "Clearing caches in $profilePath..." -InformationAction Continue

    $cachePaths = @(
        "$profilePath\AppData\Roaming\Microsoft\Teams",
        "$profilePath\AppData\Local\Microsoft\Teams",
        "$profilePath\AppData\Local\Packages\MSTeams_8wekyb3d8bbwe\LocalCache"
    )

    $cleared = 0
    $skipped = 0
    foreach ($p in $cachePaths) {
        if (Test-Path $p) {
            try {
                Remove-Item -Path "$p\*" -Recurse -Force -ErrorAction Stop
                Write-Information "  cleared: $p" -InformationAction Continue
                $cleared++
            } catch {
                Write-Warning "  skipped (in use): $p"
                $skipped++
            }
        }
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ProfilePath  = $profilePath
        Cleared      = $cleared
        Skipped      = $skipped
    }
} -ArgumentList $UserName -ErrorAction Stop
