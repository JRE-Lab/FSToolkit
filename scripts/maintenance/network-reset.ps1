<#
.SYNOPSIS netsh int ip reset + winsock reset + flush DNS. Restart required.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Write-Information 'Resetting TCP/IP stack...' -InformationAction Continue
    & netsh.exe int ip reset  | Out-Null
    Write-Information 'Resetting Winsock...' -InformationAction Continue
    & netsh.exe winsock reset | Out-Null
    Write-Information 'Flushing DNS...' -InformationAction Continue
    & ipconfig.exe /flushdns  | Out-Null
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; NetworkReset = $true; RestartRequired = $true }
} -ErrorAction Stop
