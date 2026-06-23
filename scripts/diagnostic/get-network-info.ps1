<#
.SYNOPSIS
  Gather IPv4 / MAC / gateway / DNS / DHCP for every active adapter on a remote workstation.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

$session = $null
try {
    $session = New-CimSession -ComputerName $ComputerName -ErrorAction Stop

    $adapters = Get-CimInstance -CimSession $session -ClassName Win32_NetworkAdapterConfiguration |
                Where-Object { $_.IPEnabled -eq $true }

    foreach ($a in $adapters) {
        [pscustomobject]@{
            ComputerName = $ComputerName
            Description  = $a.Description
            IPv4         = ($a.IPAddress | Where-Object { $_ -like '*.*' }) -join ', '
            Mac          = $a.MACAddress
            Gateway      = ($a.DefaultIPGateway -join ', ')
            DnsServers   = ($a.DNSServerSearchOrder -join ', ')
            DhcpEnabled  = $a.DHCPEnabled
            DhcpServer   = $a.DHCPServer
        }
    }
}
finally {
    if ($session) { Remove-CimSession -CimSession $session -ErrorAction SilentlyContinue }
}
