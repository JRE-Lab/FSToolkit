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

# Loopback normalization: the framework passes '.' (and other local aliases) for the
# local machine. Test-Connection cannot resolve '.', so pick a target it accepts for the
# actual connection test while still reporting the ORIGINAL $ComputerName in the output.
$pingTarget = $ComputerName
if ([string]::IsNullOrWhiteSpace($ComputerName) -or
    $ComputerName -eq '.' -or
    $ComputerName -eq 'localhost' -or
    $ComputerName -eq '127.0.0.1' -or
    $ComputerName -eq $env:COMPUTERNAME) {
    $pingTarget = '127.0.0.1'
}

try {
    $r = Test-Connection -TargetName $pingTarget -Count 2 -Quiet:$false -ErrorAction Stop |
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
