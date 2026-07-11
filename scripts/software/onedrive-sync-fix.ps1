<#
.SYNOPSIS Reset OneDrive sync state. Kills the client, clears cache, relaunches.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param($targetUser)

    Get-Process -Name OneDrive -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    # Translate an account name to its SID string, returning $null (not throwing) when the
    # name is unresolvable. NTAccount.Translate raises a terminating .NET exception on failure
    # that no ErrorActionPreference can trap, so contain it here.
    function Resolve-AccountSid {
        param([string]$Account)
        try {
            return (New-Object System.Security.Principal.NTAccount($Account)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            return $null
        }
    }

    # Resolve the TARGET user's profile path. Never use $env:USERPROFILE: under WinRM this
    # scriptblock runs as the connecting technician/admin, so $env:USERPROFILE would point at
    # the admin's profile on the target box, not the logged-in end user's - resetting the wrong
    # OneDrive. When no UserName was supplied, fall back to the interactively logged-in user.
    if ($targetUser) {
        $who = $targetUser
        # Prefer a domain-qualified lookup for a bare name so a local SAM account of the same
        # name cannot shadow the intended domain user (LSA resolves local-first).
        $sid = $null
        if ($targetUser -notmatch '[\\@]' -and $env:USERDOMAIN -and $env:USERDOMAIN -ne $env:COMPUTERNAME) {
            $sid = Resolve-AccountSid "$($env:USERDOMAIN)\$targetUser"
        }
        if (-not $sid) { $sid = Resolve-AccountSid $targetUser }
    } else {
        $active = Get-CimInstance -ClassName Win32_ComputerSystem | Select-Object -ExpandProperty UserName
        if (-not $active) {
            throw 'No UserName supplied and no interactively logged-in user found; cannot scope the OneDrive reset to a user profile. Re-run with the target user (e.g. --user DOMAIN\jdoe).'
        }
        $who = $active
        $sid = Resolve-AccountSid $active
    }
    if (-not $sid) {
        throw "Could not resolve user '$who' to a SID on $env:COMPUTERNAME. Verify the name (try DOMAIN\username)."
    }

    $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
    if (-not $profilePath) {
        throw "User '$who' (SID $sid) has no local profile on $env:COMPUTERNAME; nothing to reset."
    }

    $paths = @(
        "$profilePath\AppData\Local\Microsoft\OneDrive\settings",
        "$profilePath\AppData\Local\Microsoft\OneDrive\logs",
        "$profilePath\AppData\Local\Microsoft\OneDrive\setup\logs"
    )
    $cleared = 0
    foreach ($p in $paths) {
        if (Test-Path $p) {
            Remove-Item -Path "$p\*" -Recurse -Force -ErrorAction SilentlyContinue
            $cleared++
        }
    }

    # Locate OneDrive.exe. Per-user installs live under the user's LocalAppData; per-machine
    # installs (AllUsersInstall=1) live under Program Files. Check both so a per-machine install
    # doesn't false-fail as "not found".
    $candidates = @(
        "$profilePath\AppData\Local\Microsoft\OneDrive\OneDrive.exe",
        "$env:ProgramFiles\Microsoft OneDrive\OneDrive.exe",
        "${env:ProgramFiles(x86)}\Microsoft OneDrive\OneDrive.exe"
    )
    $onedriveExe = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

    # ClientReset reflects whether the reset/relaunch actually ran, not merely that OneDrive.exe
    # exists on disk.
    $clientReset = $false
    if ($onedriveExe) {
        # OneDrive.exe is a GUI-subsystem (windows) app: the call operator (&) launches it
        # detached and never populates $LASTEXITCODE, so the old `if ($LASTEXITCODE -ne 0)` gate
        # threw on essentially every run ($null -ne 0). Launch via Start-Process, which throws on
        # a genuine launch failure (-ErrorAction Stop), and derive success from the reset and
        # relaunch actually starting rather than from a meaningless exit code.
        $resetProc = Start-Process -FilePath $onedriveExe -ArgumentList '/reset' -PassThru -ErrorAction Stop
        if ($null -eq $resetProc) { throw "OneDrive /reset failed to start for '$onedriveExe'." }
        Start-Sleep -Seconds 5
        $proc = Start-Process -FilePath $onedriveExe -PassThru -ErrorAction Stop
        if ($null -eq $proc) { throw "OneDrive relaunch failed to start a process for '$onedriveExe'." }
        $clientReset = $true
    } else {
        throw "OneDrive.exe not found for user '$who' (checked the user's LocalAppData and Program Files); client was not reset."
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; CachesCleared = $cleared; ClientReset = $clientReset }
} -ErrorAction Stop
