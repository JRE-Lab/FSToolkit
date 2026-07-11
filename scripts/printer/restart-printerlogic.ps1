<#
.SYNOPSIS Restart the PrinterInstallerClientService on the target.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $svcNames = @('PrinterInstallerClientService','PrinterInstallerLauncher','PrinterLogic Client Service')
    $restarted = @()
    $failed = @()
    foreach ($s in $svcNames) {
        $svc = Get-Service -Name $s -ErrorAction SilentlyContinue
        if ($svc) {
            Write-Information "Restarting $s..." -InformationAction Continue
            try {
                Restart-Service -Name $s -Force -ErrorAction Stop
                # Only record a service as restarted once the restart actually succeeded.
                $restarted += $s
            } catch {
                $failed += "$s ($($_.Exception.Message))"
            }
        }
    }
    $result = [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ServicesRestarted = $restarted -join ', '
        Count = $restarted.Count
    }
    $result
    # Surface real failure: if any present service failed to restart, throw so the action reports Failed.
    if ($failed.Count -gt 0) {
        throw "Failed to restart: $($failed -join '; ')"
    }
} -ErrorAction Stop
