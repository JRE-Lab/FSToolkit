<#
.SYNOPSIS Repair the Default user profile so logon no longer fails with 'Profile Service'.
.NOTES
  The classic fix: take ownership of C:\Users\Default and reset its permissions to the Windows default.
  After this, a reboot is required and the affected user needs to log on with a clean slate.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $default = 'C:\Users\Default'
    if (-not (Test-Path $default)) { throw "C:\Users\Default not found on $($env:COMPUTERNAME)." }

    Write-Information 'Taking ownership of Default profile...' -InformationAction Continue
    & takeown.exe /F $default /R /D Y | Out-Null
    & icacls.exe $default /reset /T /C | Out-Null

    # Ensure registry marks the Default profile as non-corrupt
    $plist = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    $defaultEntry = Get-ChildItem $plist -ErrorAction SilentlyContinue |
        Where-Object { (Get-ItemProperty $_.PsPath).ProfileImagePath -eq $default }
    if ($defaultEntry) {
        Remove-ItemProperty -Path $defaultEntry.PsPath -Name 'RefCount' -ErrorAction SilentlyContinue
        Remove-ItemProperty -Path $defaultEntry.PsPath -Name 'State'    -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{
        ComputerName  = $env:COMPUTERNAME
        DefaultProfileFixed = $true
        RestartRequired     = $true
    }
} -ErrorAction Stop
