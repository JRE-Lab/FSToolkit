<#
.SYNOPSIS Clear Winlogon autologon registry values.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $k = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    foreach ($v in 'AutoAdminLogon','DefaultUserName','DefaultPassword','DefaultDomainName','ForceAutoLogon','AutoLogonCount') {
        Remove-ItemProperty -Path $k -Name $v -ErrorAction SilentlyContinue
    }
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; AutoLogonRemoved = $true }
} -ErrorAction Stop
