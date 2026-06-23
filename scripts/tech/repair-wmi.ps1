<#
.SYNOPSIS
  Rebuild a broken WMI repository on a remote workstation.
.NOTES
  Run this BEFORE reinstalling the SCCM client — most "SCCM is broken" problems are actually WMI.
  This takes ~30-60s and the script streams progress via Write-Information.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Write-Information 'Stopping Winmgmt service...' -InformationAction Continue
    Stop-Service -Name Winmgmt -Force -ErrorAction Stop

    Write-Information 'Resetting WMI repository...' -InformationAction Continue
    & winmgmt.exe /resetrepository
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "resetrepository returned $LASTEXITCODE — falling back to salvagerepository"
        & winmgmt.exe /salvagerepository
    }

    Write-Information 'Starting Winmgmt service...' -InformationAction Continue
    Start-Service -Name Winmgmt -ErrorAction Stop

    Write-Information 'Verifying WMI is responsive...' -InformationAction Continue
    $test = Get-CimInstance -ClassName Win32_OperatingSystem -ErrorAction Stop | Select-Object -First 1

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        WmiResponsive = $null -ne $test
        OsCaption     = $test.Caption
        RepairedAt    = Get-Date
    }
} -ErrorAction Stop
