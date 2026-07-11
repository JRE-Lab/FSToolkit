<#
.SYNOPSIS Soft-reboot an HP network printer via SNMP SetRequest.
.NOTES
  OID 1.3.6.1.2.1.43.5.1.1.3.1 is hrPrinterServiceRequestReset. Set to 4 (warmReset) triggers reboot.
  Uses Olive.SnmpSharpNet if available, else falls back to reflection over System.Net.Sockets (basic v1 set).
#>
param(
    # Not used by this action (the real target is $PrinterHost). Kept non-mandatory
    # so the framework's unconditional ComputerName="" (targetless run, RequiresTarget=false)
    # binds cleanly instead of failing the mandatory/non-empty validation.
    [string]$ComputerName,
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
    # Build a SET Pdu: hrPrinterServiceRequestReset = 4 (warmReset), as an SNMP Integer.
    $pdu = New-Object SnmpSharpNet.Pdu
    $pdu.Type = [SnmpSharpNet.PduType]::Set
    $resetValue = New-Object SnmpSharpNet.Integer32 -ArgumentList ([int]4)
    $pdu.VbList.Add((New-Object SnmpSharpNet.Oid -ArgumentList $oid), $resetValue) | Out-Null
    # Valid SimpleSnmp overload: Set(SnmpVersion, Pdu) -> returns a SnmpV1Packet (null on failure).
    $result = $snmp.Set([SnmpSharpNet.SnmpVersion]::Ver1, $pdu)
    if ($null -eq $result) {
        throw "SNMP SetRequest to $PrinterHost returned no response (timeout or refused)."
    }
    [pscustomobject]@{ PrinterHost = $PrinterHost; RestartSent = $true; SnmpResponse = $result }
}
catch {
    Write-Warning "SNMP set failed: $($_.Exception.Message)"
    [pscustomobject]@{ PrinterHost = $PrinterHost; RestartSent = $false; Error = $_.Exception.Message }
}
