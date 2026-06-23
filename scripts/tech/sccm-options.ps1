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

Invoke-Command -ComputerName $ComputerName -ArgumentList (,$toRun), $cycles -ScriptBlock {
    param($list, $map)
    $ran = @()
    foreach ($c in $list) {
        Write-Information "Triggering $c ..." -InformationAction Continue
        Invoke-CimMethod -Namespace 'root\ccm' -ClassName 'SMS_Client' `
            -MethodName 'TriggerSchedule' -Arguments @{ sScheduleID = $map[$c] } -ErrorAction SilentlyContinue | Out-Null
        $ran += $c
    }
    Write-Information 'Running gpupdate /force ...' -InformationAction Continue
    & gpupdate.exe /force | Out-Null

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        CyclesTriggered = $ran -join ', '
        GpupdateRan  = $true
    }
} -ErrorAction Stop
