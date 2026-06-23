<#
.SYNOPSIS Remove a printer driver from the target's driver store.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$DriverName
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $DriverName -ScriptBlock {
    param($name)
    try {
        Remove-PrinterDriver -Name $name -ErrorAction Stop
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Driver = $name; Removed = $true }
    }
    catch {
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Driver = $name; Removed = $false; Error = $_.Exception.Message }
    }
} -ErrorAction Stop
