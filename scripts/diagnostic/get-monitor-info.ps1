<#
.SYNOPSIS Enumerate attached monitors (make/model/serial/year) plus the current desktop resolution.
.NOTES Decodes EDID strings from WmiMonitorID; adds active resolution from the video controller.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Current desktop mode (primary) for context.
    $vc = Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue |
          Where-Object { $_.CurrentHorizontalResolution } | Select-Object -First 1
    $res = if ($vc) { "$($vc.CurrentHorizontalResolution) x $($vc.CurrentVerticalResolution) @ $($vc.CurrentRefreshRate)Hz" } else { '' }

    $monitors = Get-CimInstance -Namespace 'root\WMI' -ClassName WmiMonitorID -ErrorAction SilentlyContinue
    if (-not $monitors) {
        return [pscustomobject]@{ ComputerName=$env:COMPUTERNAME; Manufacturer='(none detected)'; Model=''; Serial=''; Year=''; ActiveResolution=$res; GPU=($vc.Name) }
    }
    $monitors | ForEach-Object {
        $mfg   = ($_.ManufacturerName | Where-Object { $_ -ne 0 } | ForEach-Object { [char]$_ }) -join ''
        $name  = ($_.UserFriendlyName | Where-Object { $_ -ne 0 } | ForEach-Object { [char]$_ }) -join ''
        $serial= ($_.SerialNumberID   | Where-Object { $_ -ne 0 } | ForEach-Object { [char]$_ }) -join ''
        [pscustomobject]@{
            ComputerName     = $env:COMPUTERNAME
            Manufacturer     = $mfg
            Model            = $name
            Serial           = $serial
            Year             = $_.YearOfManufacture
            Week             = $_.WeekOfManufacture
            ActiveResolution = $res
            GPU              = $vc.Name
        }
    }
} -ErrorAction Stop
