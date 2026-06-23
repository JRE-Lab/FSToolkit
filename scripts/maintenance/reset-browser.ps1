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

    $profileRoot = if ($targetUser) {
        $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath
    } else { 'C:\Users\*' }

    $targets = @()
    switch ($b) {
        'Chrome' { $targets += (Join-Path $profileRoot 'AppData\Local\Google\Chrome\User Data\Default') }
        'Edge'   { $targets += (Join-Path $profileRoot 'AppData\Local\Microsoft\Edge\User Data\Default') }
        'IE'     {
            # IE reset is done via reset.cmd-equivalent inetcpl.cpl RESET call
            & rundll32.exe inetcpl.cpl,ClearMyTracksByProcess 4351 | Out-Null
            return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Browser = 'IE'; Reset = $true }
        }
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
