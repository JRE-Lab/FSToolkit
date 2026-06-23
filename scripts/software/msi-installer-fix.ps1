<#
.SYNOPSIS Re-register the Windows Installer service. Restart required after.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Write-Information 'Stopping MSI service...' -InformationAction Continue
    Stop-Service -Name msiserver -Force -ErrorAction SilentlyContinue

    & msiexec.exe /unregister | Out-Null
    Start-Sleep -Seconds 1
    & msiexec.exe /regserver | Out-Null

    Write-Information 'Starting MSI service...' -InformationAction Continue
    Start-Service -Name msiserver -ErrorAction SilentlyContinue

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        MsiRegistered = $true
        RestartRequired = $true
    }
} -ErrorAction Stop
