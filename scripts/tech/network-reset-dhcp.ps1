<#
.SYNOPSIS Clear static IP config on every enabled adapter and fall back to DHCP.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $changed = @()
    Get-NetIPConfiguration | Where-Object { $_.NetAdapter.Status -eq 'Up' } | ForEach-Object {
        $idx = $_.InterfaceIndex
        $name = $_.InterfaceAlias

        # Flip IP config to DHCP
        Set-NetIPInterface -InterfaceIndex $idx -Dhcp Enabled -ErrorAction SilentlyContinue
        # Reset DNS to DHCP-supplied
        Set-DnsClientServerAddress -InterfaceIndex $idx -ResetServerAddresses -ErrorAction SilentlyContinue
        # Remove any remaining static IP
        Get-NetIPAddress -InterfaceIndex $idx -AddressFamily IPv4 -ErrorAction SilentlyContinue |
            Where-Object { $_.PrefixOrigin -eq 'Manual' } |
            Remove-NetIPAddress -Confirm:$false -ErrorAction SilentlyContinue

        $changed += $name
    }

    ipconfig /release  | Out-Null
    ipconfig /renew    | Out-Null
    ipconfig /flushdns | Out-Null

    [pscustomobject]@{
        ComputerName   = $env:COMPUTERNAME
        AdaptersReset  = $changed -join ', '
        AdapterCount   = $changed.Count
    }
} -ErrorAction Stop
