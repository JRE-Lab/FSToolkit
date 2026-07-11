<#
.SYNOPSIS Reset Chrome, Edge, or IE settings to defaults.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [ValidateSet('Chrome','IE','Edge')]
    [string]$Browser = 'Chrome'
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $Browser, $UserName -ScriptBlock {
    param($b, $targetUser)

    # IE reset does not delete a user-profile folder (it just calls inetcpl ClearMyTracksByProcess),
    # so it does not require a target user — handle it first before the Chrome/Edge user requirement.
    if ($b -eq 'IE') {
        & rundll32.exe inetcpl.cpl,ClearMyTracksByProcess 4351 | Out-Null
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Browser = 'IE'; Reset = $true }
    }

    # A Chrome/Edge reset recursively deletes the user's profile Default folder. Never fall back to a
    # 'C:\Users\*' wildcard — Resolve-Path would expand it to EVERY user and wipe all of them.
    # Require an explicit target user (supplied via the standard --user / target-user field).
    if (-not $targetUser) {
        throw "A target user is required to reset $b (refusing to reset all users on the machine). Re-run with the user set."
    }
    $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
    $profileRoot = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath

    $targets = @()
    switch ($b) {
        'Chrome' { $targets += (Join-Path $profileRoot 'AppData\Local\Google\Chrome\User Data\Default') }
        'Edge'   { $targets += (Join-Path $profileRoot 'AppData\Local\Microsoft\Edge\User Data\Default') }
    }

    $cleared = 0
    foreach ($p in $targets) {
        Resolve-Path $p -ErrorAction SilentlyContinue | ForEach-Object {
            Get-Process -Name chrome,msedge -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            Remove-Item -Path "$($_.Path)\*" -Recurse -Force -ErrorAction SilentlyContinue
            $cleared++
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Browser = $b; ProfilesCleared = $cleared }
} -ErrorAction Stop
