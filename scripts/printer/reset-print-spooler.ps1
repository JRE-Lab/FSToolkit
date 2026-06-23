<#
.SYNOPSIS
  Clear stuck print jobs and restart the print spooler on a remote workstation.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Write-Information 'Stopping Spooler service...' -InformationAction Continue
    Stop-Service -Name Spooler -Force -ErrorAction Stop

    $spoolDir = 'C:\Windows\System32\spool\PRINTERS'
    if (Test-Path $spoolDir) {
        $jobs = Get-ChildItem -Path $spoolDir -ErrorAction SilentlyContinue
        Write-Information "Removing $($jobs.Count) spooled job file(s)..." -InformationAction Continue
        $jobs | Remove-Item -Force -ErrorAction SilentlyContinue
    }

    Write-Information 'Starting Spooler service...' -InformationAction Continue
    Start-Service -Name Spooler -ErrorAction Stop

    $svc = Get-Service -Name Spooler
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        SpoolerStatus = $svc.Status.ToString()
        JobsCleared   = $jobs.Count
    }
} -ErrorAction Stop
