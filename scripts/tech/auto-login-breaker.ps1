<#
.SYNOPSIS Remove Winlogon auto-logon values so the next boot prompts for creds.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    foreach ($name in 'AutoAdminLogon','DefaultUserName','DefaultPassword','DefaultDomainName','ForceAutoLogon') {
        Remove-ItemProperty -Path $key -Name $name -ErrorAction SilentlyContinue
    }
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; AutoLogonCleared = $true }
} -ErrorAction Stop
