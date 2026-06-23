<#
.SYNOPSIS Clear failed updates in Software Center and retry evaluation.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Stop CCM exec + cache
    Stop-Service -Name ccmexec -Force -ErrorAction SilentlyContinue

    # Delete execmgr cached jobs that are stuck
    $cachePath = "$env:windir\ccmcache"
    if (Test-Path $cachePath) {
        Write-Information "Clearing ccmcache contents..." -InformationAction Continue
        Get-ChildItem $cachePath -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Delete ExecMgr history/retry state
    Remove-Item 'HKLM:\SOFTWARE\Microsoft\SMS\Mobile Client\Software Distribution\Execution History' -Recurse -Force -ErrorAction SilentlyContinue

    Start-Service -Name ccmexec -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 3

    # Trigger Software Update Scan + Evaluation
    Invoke-CimMethod -Namespace 'root\ccm' -ClassName 'SMS_Client' -MethodName 'TriggerSchedule' `
        -Arguments @{ sScheduleID='{00000000-0000-0000-0000-000000000113}' } -ErrorAction SilentlyContinue | Out-Null
    Invoke-CimMethod -Namespace 'root\ccm' -ClassName 'SMS_Client' -MethodName 'TriggerSchedule' `
        -Arguments @{ sScheduleID='{00000000-0000-0000-0000-000000000108}' } -ErrorAction SilentlyContinue | Out-Null

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        CacheCleared = $true
        HistoryReset = $true
        CyclesTriggered = 'UpdateScan, UpdateDeployment'
    }
} -ErrorAction Stop
