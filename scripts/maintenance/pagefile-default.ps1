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
    # Re-query so the reported state reflects what actually took effect, not an assumption.
    # If the Set above silently failed (e.g. access denied), AutomaticManagedPagefile is
    # still $false and we report that instead of a false success.
    $managed = [bool](Get-CimInstance -ClassName Win32_ComputerSystem).AutomaticManagedPagefile
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; PagefileManaged = $managed }
} -ErrorAction Stop
