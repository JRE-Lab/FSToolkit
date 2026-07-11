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
        # Emit the result row for the grid, then re-throw so the host marks the action Failed.
        # (matches the throw-on-failure design of sibling remove-printer.ps1 / restart-printerlogic.ps1)
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Driver = $name; Removed = $false; Error = $_.Exception.Message }
        throw "Remove-PrinterDriver failed for '$name': $($_.Exception.Message)"
    }
} -ErrorAction Stop
