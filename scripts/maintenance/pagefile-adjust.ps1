<#
.SYNOPSIS Size the page file as 1x-1.5x RAM based on installed memory. Restart required.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $cs = Get-CimInstance -ClassName Win32_ComputerSystem
    $ramMB = [int]($cs.TotalPhysicalMemory / 1MB)

    # Switch off auto-managed
    if ($cs.AutomaticManagedPagefile) {
        $cs | Set-CimInstance -Property @{ AutomaticManagedPagefile = $false } -ErrorAction SilentlyContinue
    }

    # Remove existing
    Get-CimInstance -ClassName Win32_PageFileSetting -ErrorAction SilentlyContinue |
        Remove-CimInstance -ErrorAction SilentlyContinue

    # Recreate with 1x min, 1.5x max (common practice)
    $minMB = $ramMB
    $maxMB = [int]($ramMB * 1.5)

    New-CimInstance -ClassName Win32_PageFileSetting -Property @{
        Name = 'C:\pagefile.sys'
        InitialSize = $minMB
        MaximumSize = $maxMB
    } -ErrorAction Stop | Out-Null

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        RamMB = $ramMB
        InitialSizeMB = $minMB
        MaxSizeMB = $maxMB
        RestartRequired = $true
    }
} -ErrorAction Stop
