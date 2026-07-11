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
    $taskName   = 'FSToolkit_LaunchTaskMgr'
    $launched   = $false
    $lastResult = $null
    try {
        $action   = New-ScheduledTaskAction -Execute 'taskmgr.exe'
        $trigger  = New-ScheduledTaskTrigger -Once -At (Get-Date).AddSeconds(2)
        $principal= New-ScheduledTaskPrincipal -GroupId 'INTERACTIVE' -RunLevel Highest
        Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger `
            -Principal $principal -Force -ErrorAction Stop | Out-Null
        Start-ScheduledTask -TaskName $taskName -ErrorAction Stop
        Start-Sleep -Seconds 3
        # Verify the task actually launched taskmgr rather than assuming success. On a box with no
        # interactive session the INTERACTIVE principal has nothing to run in, so the run fails
        # (e.g. 0x800710E0) even though Register/Start did not throw.
        $info = Get-ScheduledTaskInfo -TaskName $taskName -ErrorAction SilentlyContinue
        if ($info) { $lastResult = $info.LastTaskResult }
        # 0 = completed OK; 267009 (0x41301) = action still running (taskmgr window is open).
        $launched = ($lastResult -eq 0) -or ($lastResult -eq 267009)
    }
    finally {
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Launched = $launched; LastTaskResult = $lastResult }
} -ErrorAction Stop
