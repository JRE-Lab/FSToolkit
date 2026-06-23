<#
.SYNOPSIS Remove stale DISPLAY entries so Windows re-detects monitors cleanly.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Non-present devices under DISPLAY
    $displayKey = 'HKLM:\SYSTEM\CurrentControlSet\Enum\DISPLAY'
    if (-not (Test-Path $displayKey)) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; MonitorsRemoved = 0 }
    }

    $removed = 0
    Get-ChildItem $displayKey -ErrorAction SilentlyContinue | ForEach-Object {
        $monitorFamily = $_
        Get-ChildItem $monitorFamily.PsPath -ErrorAction SilentlyContinue | ForEach-Object {
            $instance = $_
            $present = $false
            try {
                $props = Get-ItemProperty -Path "$($instance.PsPath)\Device Parameters" -ErrorAction SilentlyContinue
                # If no "EDID" property it's likely a stale entry
                if ($props -and $props.EDID) { $present = $true }
            } catch { }

            if (-not $present) {
                Write-Information "Removing stale monitor entry $($instance.PSChildName)" -InformationAction Continue
                Remove-Item -Path $instance.PsPath -Recurse -Force -ErrorAction SilentlyContinue
                $removed++
            }
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; MonitorsRemoved = $removed }
} -ErrorAction Stop
