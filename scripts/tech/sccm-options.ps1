<#
.SYNOPSIS Trigger SCCM client actions on the target + run gpupdate /force.
.NOTES
  Schedule GUIDs reference: https://learn.microsoft.com/en-us/mem/configmgr/develop/reference/core/clients/client-classes/ccm-client-schedule-codes
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [ValidateSet('MachinePolicy','ApplicationEvaluation','HardwareInventory','SoftwareInventory','UpdateScan','UpdateDeployment','All')]
    [string]$Cycle = 'MachinePolicy'
)
$ErrorActionPreference = 'Stop'

$cycles = @{
    'MachinePolicy'         = '{00000000-0000-0000-0000-000000000021}'
    'ApplicationEvaluation' = '{00000000-0000-0000-0000-000000000121}'
    'HardwareInventory'     = '{00000000-0000-0000-0000-000000000001}'
    'SoftwareInventory'     = '{00000000-0000-0000-0000-000000000002}'
    'UpdateScan'            = '{00000000-0000-0000-0000-000000000113}'
    'UpdateDeployment'      = '{00000000-0000-0000-0000-000000000108}'
}

$toRun = if ($Cycle -eq 'All') { $cycles.Keys } else { @($Cycle) }

Invoke-Command -ComputerName $ComputerName -ArgumentList $toRun, $cycles -ScriptBlock {
    param($list, $map)
    $ran = @()
    $failures = @()
    foreach ($c in $list) {
        Write-Information "Triggering $c ..." -InformationAction Continue
        try {
            Invoke-CimMethod -Namespace 'root\ccm' -ClassName 'SMS_Client' `
                -MethodName 'TriggerSchedule' -Arguments @{ sScheduleID = $map[$c] } -ErrorAction Stop | Out-Null
            $ran += $c
        } catch {
            $failures += "$c ($($_.Exception.Message))"
        }
    }
    Write-Information 'Running gpupdate /force ...' -InformationAction Continue
    & gpupdate.exe /force | Out-Null
    $gpupdateRan = ($LASTEXITCODE -eq 0)
    if (-not $gpupdateRan) {
        $failures += "gpupdate /force (exit code $LASTEXITCODE)"
    }

    # Surface failure detail without throwing. A script `throw` is a terminating RuntimeException
    # that PowerShellHost.InvokeWithStreamsAsync rethrows before it returns the collected results,
    # so throwing here would discard the [pscustomobject] below and erase the record of what
    # actually succeeded (e.g. GpupdateRan). Report failures on the Warning stream (which the host
    # does surface) and derive Success from the real outcome instead.
    if ($failures.Count -gt 0) {
        Write-Warning "SCCM/gpupdate steps failed: $($failures -join '; ')"
    }

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        CyclesTriggered = $ran -join ', '
        GpupdateRan     = $gpupdateRan
        CyclesFailed    = $failures -join '; '
        Success         = ($failures.Count -eq 0)
    }
} -ErrorAction Stop
