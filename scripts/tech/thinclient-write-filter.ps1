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
