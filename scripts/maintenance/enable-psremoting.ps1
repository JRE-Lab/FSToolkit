<#
.SYNOPSIS Enable PowerShell remoting on the target.
.NOTES
  Requires existing admin access via some other channel (WMI, PsExec). This script uses WMI's
  Win32_Process Create to run Enable-PSRemoting remotely without needing WinRM first.

  Win32_Process.Create is FIRE-AND-FORGET: its ReturnValue only reports whether the child
  powershell.exe was spawned, never whether Enable-PSRemoting itself succeeded. Deriving Success
  from ReturnValue alone reports Success=True even when remoting is still disabled/blocked by GPO,
  so every subsequent connection silently fails. We therefore wait for the spawned process to exit,
  then verify remoting is actually reachable with Test-WSMan (from this box, the same way later
  actions connect) and derive Success from that post-check.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

$command = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Enable-PSRemoting -Force -SkipNetworkProfileCheck"'

# Loopback: '.', '', 'localhost', '127.0.0.1' or this machine's name all mean "the local box".
# For a local target, invoke Win32_Process Create locally (no -ComputerName) so we don't attempt a
# remote WSMan/DCOM call to enable the very remoting we're bootstrapping.
$isLocal = [string]::IsNullOrWhiteSpace($ComputerName) -or
    $ComputerName -in @('.', 'localhost', '127.0.0.1', $env:COMPUTERNAME)

if ($isLocal) {
    Write-Information "Invoking Enable-PSRemoting locally via WMI..." -InformationAction Continue
    $result = Invoke-CimMethod -ClassName Win32_Process -MethodName Create `
        -Arguments @{ CommandLine = $command } -ErrorAction Stop
}
else {
    Write-Information "Invoking Enable-PSRemoting on $ComputerName via WMI..." -InformationAction Continue
    $result = Invoke-CimMethod -ComputerName $ComputerName -ClassName Win32_Process -MethodName Create `
        -Arguments @{ CommandLine = $command } -ErrorAction Stop
}

$spawned  = ($result.ReturnValue -eq 0)
$verified = $false
$detail   = $null

if (-not $spawned) {
    $detail = "Win32_Process.Create did not spawn the bootstrap process (ReturnValue=$($result.ReturnValue))."
}
else {
    # Win32_Process.Create returned immediately with a ProcessId; the child is still applying
    # Enable-PSRemoting. Wait for that process to exit before verifying so we don't test
    # mid-configuration. Poll the target's process list (via WMI, same channel we just used).
    $procId = $result.ProcessId
    if ($procId) {
        $deadline = (Get-Date).AddSeconds(60)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Seconds 2
            try {
                if ($isLocal) {
                    $running = Get-CimInstance -ClassName Win32_Process -Filter "ProcessId = $procId" -ErrorAction Stop
                }
                else {
                    $running = Get-CimInstance -ComputerName $ComputerName -ClassName Win32_Process `
                        -Filter "ProcessId = $procId" -ErrorAction Stop
                }
            }
            catch { $running = $null }
            if (-not $running) { break }
        }
    }

    # Post-check: the whole point of Enable-PSRemoting is that WinRM is now reachable. Test-WSMan
    # confirms the service, listener and firewall exception are actually up -- exactly what every
    # subsequent PSRemoting connection depends on. Retry briefly to absorb service-start races.
    for ($i = 0; $i -lt 5 -and -not $verified; $i++) {
        try {
            if ($isLocal) {
                $null = Test-WSMan -ErrorAction Stop
            }
            else {
                $null = Test-WSMan -ComputerName $ComputerName -ErrorAction Stop
            }
            $verified = $true
            $detail   = "Remoting verified reachable via Test-WSMan."
        }
        catch {
            $detail = "Bootstrap process launched but remoting is not reachable: $($_.Exception.Message)"
            if ($i -lt 4) { Start-Sleep -Seconds 3 }
        }
    }
}

[pscustomobject]@{
    ComputerName     = $ComputerName
    WmiReturnCode    = $result.ReturnValue
    ProcessId        = $result.ProcessId
    RemotingVerified = $verified
    Detail           = $detail
    Success          = ($spawned -and $verified)
}
