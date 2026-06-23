<#
.SYNOPSIS Launch taskmgr.exe in the active interactive session on the target.
.NOTES
  Uses the SysInternals "PsExec-like" pattern built into schtasks to run as the logged-on user.
  Alternative implementations use PsExec.exe /i — we avoid shipping PsExec dependency.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Create a one-shot scheduled task to run taskmgr interactively, trigger it, then delete.
    $taskName = 'FSToolkit_LaunchTaskMgr'
    $action   = New-ScheduledTaskAction -Execute 'taskmgr.exe'
    $trigger  = New-ScheduledTaskTrigger -Once -At (Get-Date).AddSeconds(2)
    $principal= New-ScheduledTaskPrincipal -GroupId 'INTERACTIVE' -RunLevel Highest
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger `
        -Principal $principal -Force | Out-Null
    Start-ScheduledTask -TaskName $taskName
    Start-Sleep -Seconds 3
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Launched = $true }
} -ErrorAction Stop
