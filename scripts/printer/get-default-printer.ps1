<#
.SYNOPSIS
  Show the default printer for the currently logged-in user on a remote workstation.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $default = Get-CimInstance -ClassName Win32_Printer | Where-Object Default -eq $true

    if (-not $default) {
        Write-Warning 'No default printer set — Windows is probably managing default automatically.'
        return [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            HasDefault   = $false
            PrinterName  = $null
        }
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        HasDefault   = $true
        PrinterName  = $default.Name
        DriverName   = $default.DriverName
        PortName     = $default.PortName
        Network      = $default.Network
    }
} -ErrorAction Stop
