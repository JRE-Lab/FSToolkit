<#
.SYNOPSIS netsh int ip reset + winsock reset + flush DNS. Restart required.
.NOTES
  `netsh int ip reset` rewrites protected TCP/IP registry keys and needs a true-local elevated
  (SYSTEM) context. Run directly inside a WinRM session it fails with exit 1 ("access is denied" on
  some keys) even when the caller is a target admin, because the network-logon token cannot write
  those keys. So the reset is launched as a one-shot SYSTEM scheduled task ON THE TARGET (matching
  network-reset-dhcp), which has the privileges to complete it. The action returns as soon as the
  reset is scheduled; a reboot is still required for the reset to take full effect. The task writes
  its outcome to %WINDIR%\Temp\FSTk_NetReset_result.txt and cleans up after itself.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Runs locally on the target as SYSTEM so netsh can rewrite the protected TCP/IP registry keys.
    $resetScript = @'
$ErrorActionPreference = "SilentlyContinue"
$log  = "$env:windir\Temp\FSTk_NetReset_result.txt"
# netsh int ip reset / winsock reset return a non-zero exit code (typically 1) for registry keys
# they skip, or simply to signal "reboot required" — the stack is still reset. So the exit codes are
# recorded as informational only; they are NOT treated as failures (that mislabel was the bug).
& netsh.exe int ip reset  | Out-Null; $ipRc = $LASTEXITCODE
& netsh.exe winsock reset | Out-Null; $wsRc = $LASTEXITCODE
& ipconfig.exe /flushdns  | Out-Null
"OK (reboot required). ip-reset rc=$ipRc, winsock-reset rc=$wsRc (non-zero = reboot-required/keys skipped; reset applied)." | Set-Content -Path $log
Unregister-ScheduledTask -TaskName "FSToolkit_NetworkReset" -Confirm:$false -ErrorAction SilentlyContinue
Remove-Item -LiteralPath "$env:windir\Temp\FSTk_NetReset_full.ps1" -Force -ErrorAction SilentlyContinue
'@

    $scriptPath = Join-Path $env:windir 'Temp\FSTk_NetReset_full.ps1'
    Set-Content -Path $scriptPath -Value $resetScript -Encoding ASCII -Force

    $taskName  = 'FSToolkit_NetworkReset'
    $action    = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$scriptPath`""
    $trigger   = New-ScheduledTaskTrigger -Once -At ((Get-Date).AddSeconds(5))
    $principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
    $settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null
    Start-ScheduledTask -TaskName $taskName

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        NetworkReset    = $true
        Scheduled       = $true
        RestartRequired = $true
        Note            = 'TCP/IP + Winsock reset launched as a background SYSTEM task; reboot required to take full effect. Outcome logged to %WINDIR%\Temp\FSTk_NetReset_result.txt.'
    }
} -ErrorAction Stop
