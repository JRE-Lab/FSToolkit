<#
.SYNOPSIS Enable / disable / gpupdate the Unified Write Filter on thin clients.
.NOTES
  Enable / Disable trigger a reboot. Gpupdate does not.
  Wyse ThinOS devices use a different mechanism — this targets Windows-based thin clients with UWF.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [ValidateSet('Enable','Disable','Gpupdate')]
    [string]$Mode = 'Gpupdate'
)
$ErrorActionPreference = 'Stop'

# Local-target guard. The framework's loopback shim runs Invoke-Command in-process whenever
# -ComputerName resolves to THIS machine (empty / '.' / 'localhost' / '127.0.0.1' / this
# hostname). For Enable/Disable that means uwfmgr toggle + `shutdown.exe /r /t 0` would run on
# the operator's own box (the machine hosting FSToolkit), not a remote thin client — an
# unintended self-reboot. Refuse the destructive modes on a local target; the technician must
# target the remote thin client by hostname. Gpupdate is non-destructive and is allowed locally.
$isLocalTarget = [string]::IsNullOrWhiteSpace($ComputerName) -or
    $ComputerName -eq '.' -or
    $ComputerName -ieq 'localhost' -or
    $ComputerName -eq '127.0.0.1' -or
    (($ComputerName -split '\.')[0] -ieq $env:COMPUTERNAME)

if ($isLocalTarget -and ($Mode -eq 'Enable' -or $Mode -eq 'Disable')) {
    throw "Mode '$Mode' toggles the Unified Write Filter and then reboots the target. The target resolved to the LOCAL machine ('$ComputerName'), so this would reboot the computer running FSToolkit instead of a remote thin client. Re-run against the remote thin client by hostname. (Gpupdate mode is safe to run against the local machine.)"
}

Invoke-Command -ComputerName $ComputerName -ArgumentList $Mode -ScriptBlock {
    param($mode)
    switch ($mode) {
        'Enable' {
            & uwfmgr.exe filter enable | Out-Null
            Write-Information 'Write filter enabled — rebooting in 15s.' -InformationAction Continue
            Start-Sleep -Seconds 15
            & shutdown.exe /r /t 0
        }
        'Disable' {
            & uwfmgr.exe filter disable | Out-Null
            Write-Information 'Write filter disabled — rebooting in 15s.' -InformationAction Continue
            Start-Sleep -Seconds 15
            & shutdown.exe /r /t 0
        }
        'Gpupdate' {
            & gpupdate.exe /force | Out-Null
        }
    }
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Mode = $mode; Done = $true }
} -ErrorAction Stop
