<#
.SYNOPSIS Remove a user's Outlook profile so Outlook re-creates it on next launch.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

if (-not $UserName) { throw 'UserName parameter is required for this action.' }

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param($targetUser)

    # Load the user's hive if they're not logged on
    $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
    $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid").ProfileImagePath
    $hiveFile = Join-Path $profilePath 'NTUSER.DAT'

    $hiveLoaded = $false
    if (-not (Test-Path "Registry::HKEY_USERS\$sid")) {
        & reg.exe load "HKU\$sid" $hiveFile | Out-Null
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

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; User = $targetUser; ProfilesCleared = $cleared }
} -ErrorAction Stop
