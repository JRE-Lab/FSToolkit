<#
.SYNOPSIS
  Ping a remote workstation and return latency.
.NOTES
  Emits a single PSCustomObject with { ComputerName, Online, LatencyMs, Address }.
  Uses Test-Connection for cross-platform PowerShell 7 compatibility.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'
Write-Information "Pinging $ComputerName..."

try {
    $r = Test-Connection -TargetName $ComputerName -Count 2 -Quiet:$false -ErrorAction Stop |
         Select-Object -First 1

    [pscustomobject]@{
        ComputerName = $ComputerName
        Online       = $true
        LatencyMs    = [int]$r.Latency
        Address      = $r.Address.IPAddressToString
    }
}
catch {
    Write-Warning "Host unreachable: $($_.Exception.Message)"
    [pscustomobject]@{
        ComputerName = $ComputerName
        Online       = $false
        LatencyMs    = $null
        Address      = $null
    }
}
