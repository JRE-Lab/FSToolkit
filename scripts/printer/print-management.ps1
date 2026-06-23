<#
.SYNOPSIS Summarize printers + queues on the target, and open printmanagement.msc for hands-on work.
.NOTES Returns a row per printer (status, port, queued/stuck jobs) so you see problems immediately.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

# Pull printer + queue summary from the target.
$rows = Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Printer -ErrorAction SilentlyContinue | ForEach-Object {
        $jobs = @(Get-PrintJob -PrinterName $_.Name -ErrorAction SilentlyContinue)
        $stuck = @($jobs | Where-Object { $_.JobStatus -match 'Error|Blocked|Paused|Offline' }).Count
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Printer      = $_.Name
            Status       = $_.PrinterStatus
            Port         = $_.PortName
            Driver       = $_.DriverName
            Default      = [bool]$_.Default
            Queued       = $jobs.Count
            Stuck        = $stuck
            Shared       = [bool]$_.Shared
        }
    }
} -ErrorAction Stop

# Convenience: open the MMC locally pointed at the target (non-fatal if it fails).
try { Start-Process 'printmanagement.msc' -ArgumentList "/computer=$ComputerName" -ErrorAction Stop } catch {}

$rows
