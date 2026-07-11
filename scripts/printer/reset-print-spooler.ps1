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

    # Derive the spool directory from the print subsystem's configured location
    # (DefaultSpoolDirectory), falling back to %SystemRoot%. Never assume C:.
    $spoolDir = (Get-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control\Print\Printers' -Name DefaultSpoolDirectory -ErrorAction SilentlyContinue).DefaultSpoolDirectory
    if ([string]::IsNullOrWhiteSpace($spoolDir)) {
        $spoolDir = Join-Path $env:SystemRoot 'System32\spool\PRINTERS'
    }

    $cleared = 0
    if (Test-Path -LiteralPath $spoolDir) {
        $jobFiles = @(Get-ChildItem -Path $spoolDir -File -ErrorAction SilentlyContinue)
        Write-Information "Removing $($jobFiles.Count) spooled job file(s)..." -InformationAction Continue
        foreach ($f in $jobFiles) {
            Remove-Item -LiteralPath $f.FullName -Force -ErrorAction SilentlyContinue
            # Only count a file as cleared if it is actually gone after the attempt.
            if (-not (Test-Path -LiteralPath $f.FullName)) { $cleared++ }
        }
    }

    Write-Information 'Starting Spooler service...' -InformationAction Continue
    Start-Service -Name Spooler -ErrorAction Stop

    $svc = Get-Service -Name Spooler
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        SpoolerStatus = $svc.Status.ToString()
        JobsCleared   = $cleared
    }
} -ErrorAction Stop
