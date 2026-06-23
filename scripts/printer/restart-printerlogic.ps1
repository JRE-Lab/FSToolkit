<#
.SYNOPSIS Restart the PrinterInstallerClientService on the target.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $svcNames = @('PrinterInstallerClientService','PrinterInstallerLauncher','PrinterLogic Client Service')
    $restarted = @()
    foreach ($s in $svcNames) {
        $svc = Get-Service -Name $s -ErrorAction SilentlyContinue
        if ($svc) {
            Write-Information "Restarting $s..." -InformationAction Continue
            Restart-Service -Name $s -Force -ErrorAction SilentlyContinue
            $restarted += $s
        }
    }
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ServicesRestarted = $restarted -join ', '
        Count = $restarted.Count
    }
} -ErrorAction Stop
