<#
.SYNOPSIS Remove a user's Outlook profile so Outlook re-creates it on next launch.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

if (-not $UserName) { throw 'UserName parameter is required for this action.' }

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param($targetUser)

    # Resolve the user's SID (throws a clear .NET error if the account cannot be resolved).
    $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value

    # Find the user's local profile. If they have never logged on to this machine there is no
    # ProfileList entry -- that is a clean "nothing to clear" result, not an error. (Note: the
    # parent scope's $ErrorActionPreference='Stop' does not propagate into this remote runspace,
    # so we must guard the lookup explicitly instead of relying on a terminating error.)
    $profileKey = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid"
    $profilePath = $null
    if (Test-Path $profileKey) {
        $profilePath = (Get-ItemProperty -Path $profileKey -ErrorAction SilentlyContinue).ProfileImagePath
    }
    if (-not $profilePath) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; User = $targetUser; ProfilesCleared = 0; Note = 'No local profile for this user on the target machine' }
    }

    $hiveFile = Join-Path $profilePath 'NTUSER.DAT'

    $hiveLoaded = $false
    if (-not (Test-Path "Registry::HKEY_USERS\$sid")) {
        # User is not logged on and their hive file is missing -> nothing to load, nothing to clear.
        if (-not (Test-Path $hiveFile)) {
            return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; User = $targetUser; ProfilesCleared = 0; Note = "User profile hive not found at '$hiveFile'" }
        }
        $loadOutput = & reg.exe load "HKU\$sid" $hiveFile 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to load registry hive '$hiveFile' for user '$targetUser' (reg.exe exit code $LASTEXITCODE): $loadOutput"
        }
        $hiveLoaded = $true
    }

    $outlookProfiles = @(
        "Registry::HKEY_USERS\$sid\Software\Microsoft\Office\16.0\Outlook\Profiles"
        "Registry::HKEY_USERS\$sid\Software\Microsoft\Office\15.0\Outlook\Profiles"
        "Registry::HKEY_USERS\$sid\Software\Microsoft\Windows NT\CurrentVersion\Windows Messaging Subsystem\Profiles"
    )

    $cleared = 0
    foreach ($p in $outlookProfiles) {
        if (Test-Path $p) {
            Write-Information "Clearing $p" -InformationAction Continue
            Get-ChildItem $p -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
            $cleared++
        }
    }

    if ($hiveLoaded) {
        [gc]::Collect(); [gc]::WaitForPendingFinalizers()
        & reg.exe unload "HKU\$sid" | Out-Null
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; User = $targetUser; ProfilesCleared = $cleared; Note = '' }
} -ErrorAction Stop
