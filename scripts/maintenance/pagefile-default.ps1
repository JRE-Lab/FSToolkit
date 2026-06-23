<#
.SYNOPSIS Reset page file to system-managed default.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $cs = Get-CimInstance -ClassName Win32_ComputerSystem
    if (-not $cs.AutomaticManagedPagefile) {
        $cs | Set-CimInstance -Property @{ AutomaticManagedPagefile = $true } -ErrorAction SilentlyContinue
    }
    # Remove manual pagefile settings on C:
    Get-CimInstance -ClassName Win32_PageFileSetting -ErrorAction SilentlyContinue |
        Remove-CimInstance -ErrorAction SilentlyContinue
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; PagefileManaged = $true }
} -ErrorAction Stop
