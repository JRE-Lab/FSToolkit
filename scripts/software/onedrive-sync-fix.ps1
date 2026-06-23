<#
.SYNOPSIS Reset OneDrive sync state. Kills the client, clears cache, relaunches.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param($targetUser)

    Get-Process -Name OneDrive -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    # Resolve profile path
    $profilePath = if ($targetUser) {
        $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath
    } else {
        $env:USERPROFILE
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

    # Reset client
    $onedriveExe = "$profilePath\AppData\Local\Microsoft\OneDrive\OneDrive.exe"
    if (Test-Path $onedriveExe) {
        & $onedriveExe /reset
        Start-Sleep -Seconds 5
        Start-Process -FilePath $onedriveExe
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; CachesCleared = $cleared; ClientReset = (Test-Path $onedriveExe) }
} -ErrorAction Stop
