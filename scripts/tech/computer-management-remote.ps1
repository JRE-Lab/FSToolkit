<#
.SYNOPSIS Launch compmgmt.msc on the operator's workstation pointed at the target.
.NOTES This is a local-launch operation, not remote-execution — it opens the MMC locally with /computer=<target>.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'
Write-Information "Opening compmgmt.msc against $ComputerName..." -InformationAction Continue
Start-Process -FilePath 'compmgmt.msc' -ArgumentList "/computer=$ComputerName" -ErrorAction Stop
[pscustomobject]@{ ComputerName = $ComputerName; Launched = $true }
