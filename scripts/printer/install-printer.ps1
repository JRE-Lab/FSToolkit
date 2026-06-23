<#
.SYNOPSIS Install a network (\\server\queue) or local (name+port) printer on the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$PrinterPath,
    [string]$PortName = 'USB001'
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $PrinterPath, $PortName -ScriptBlock {
    param($path, $port)

    if ($path -like '\\*') {
        # Network printer
        Write-Information "Adding network printer $path" -InformationAction Continue
        Add-Printer -ConnectionName $path -ErrorAction Stop
        [pscustomobject]@{ ComputerName=$env:COMPUTERNAME; Type='Network'; Path=$path; Installed=$true }
    }
    else {
        # Local printer — assumes the driver with that name is already available in the driver store
        Write-Information "Adding local printer '$path' on port $port" -InformationAction Continue
        if (-not (Get-PrinterPort -Name $port -ErrorAction SilentlyContinue)) {
            Add-PrinterPort -Name $port -ErrorAction SilentlyContinue
        }
        Add-Printer -Name $path -DriverName $path -PortName $port -ErrorAction Stop
        [pscustomobject]@{ ComputerName=$env:COMPUTERNAME; Type='Local'; Path=$path; Port=$port; Installed=$true }
    }
} -ErrorAction Stop
