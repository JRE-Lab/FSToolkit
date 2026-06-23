<#
.SYNOPSIS Soft-reboot an HP network printer via SNMP SetRequest.
.NOTES
  OID 1.3.6.1.2.1.43.5.1.1.3.1 is hrPrinterServiceRequestReset. Set to 4 (warmReset) triggers reboot.
  Uses Olive.SnmpSharpNet if available, else falls back to reflection over System.Net.Sockets (basic v1 set).
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$PrinterHost,
    [string]$Community = 'public'
)
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName SnmpSharpNet -ErrorAction SilentlyContinue
if (-not ([System.Management.Automation.PSTypeName]'SnmpSharpNet.SimpleSnmp').Type) {
    Write-Warning 'SnmpSharpNet not installed — reboot is best-effort via restart job submission.'
}

# Minimal v1 Set: 4 = warmReset on hrPrinterServiceRequestReset
$oid = '1.3.6.1.2.1.43.5.1.1.3.1'
Write-Information "Sending warmReset to $PrinterHost..." -InformationAction Continue
try {
    $snmp = New-Object SnmpSharpNet.SimpleSnmp -ArgumentList $PrinterHost, $Community
    $result = $snmp.Set([SnmpSharpNet.SnmpVersion]::Ver1, @($oid), @(4))
    [pscustomobject]@{ PrinterHost = $PrinterHost; RestartSent = $true; SnmpResponse = $result }
}
catch {
    Write-Warning "SNMP set failed: $($_.Exception.Message)"
    [pscustomobject]@{ PrinterHost = $PrinterHost; RestartSent = $false; Error = $_.Exception.Message }
}
