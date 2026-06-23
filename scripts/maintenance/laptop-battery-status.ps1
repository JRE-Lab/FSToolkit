<#
.SYNOPSIS Report battery design vs current capacity, state, and cycle count.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $battery = Get-CimInstance -ClassName Win32_Battery -ErrorAction SilentlyContinue
    if (-not $battery) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; HasBattery = $false }
    }

    $staticData = Get-CimInstance -Namespace 'root\WMI' -ClassName BatteryStaticData -ErrorAction SilentlyContinue | Select-Object -First 1
    $fullCharged = Get-CimInstance -Namespace 'root\WMI' -ClassName BatteryFullChargedCapacity -ErrorAction SilentlyContinue | Select-Object -First 1
    $cycles = Get-CimInstance -Namespace 'root\WMI' -ClassName BatteryCycleCount -ErrorAction SilentlyContinue | Select-Object -First 1

    $designCap = $staticData.DesignedCapacity
    $currentCap = $fullCharged.FullChargedCapacity
    $health = if ($designCap -gt 0 -and $currentCap -gt 0) { [math]::Round(($currentCap / $designCap) * 100, 1) } else { $null }

    [pscustomobject]@{
        ComputerName      = $env:COMPUTERNAME
        HasBattery        = $true
        Status            = $battery.Status
        EstimatedCharge   = "$($battery.EstimatedChargeRemaining)%"
        BatteryStatus     = switch ($battery.BatteryStatus) { 1 {'Discharging'} 2 {'AC'} 3 {'Fully charged'} default {'Other'} }
        DesignCapacity_mWh = $designCap
        CurrentCapacity_mWh = $currentCap
        HealthPercent     = $health
        CycleCount        = $cycles.CycleCount
    }
} -ErrorAction Stop
