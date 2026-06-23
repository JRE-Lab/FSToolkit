<#
.SYNOPSIS Enumerate every installed printer on the target.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Printer | ForEach-Object {
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Name         = $_.Name
            Driver       = $_.DriverName
            Port         = $_.PortName
            Shared       = $_.Shared
            Type         = $_.Type.ToString()
            IsDefault    = [bool]((Get-CimInstance Win32_Printer -Filter "Name = '$($_.Name.Replace("'","''"))'").Default)
        }
    }
} -ErrorAction Stop
