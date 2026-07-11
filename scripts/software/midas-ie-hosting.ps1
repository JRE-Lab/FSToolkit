<#
.SYNOPSIS Enable 64-bit IE hosting for Midas.
.NOTES
  SITE-SPECIFIC. The v9.4 original sets registry values under the Midas company key.
  Confirm paths match your Midas install before running.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # ===== CUSTOMIZE FOR YOUR MIDAS VERSION =====
    # Typical: set the Midas app to use 64-bit IE rendering for WebForms controls
    $midasKeys = @(
        'HKLM:\SOFTWARE\Midas\Settings',
        'HKLM:\SOFTWARE\WOW6432Node\Midas\Settings'
    )
    # ============================================

    $patched = 0
    $failures = @()
    foreach ($k in $midasKeys) {
        if (Test-Path $k) {
            try {
                Set-ItemProperty -Path $k -Name 'HostBrowser64Bit' -Value 1 -Type DWord -ErrorAction Stop
                $patched++
            }
            catch {
                $failures += "HostBrowser64Bit on '$k': $($_.Exception.Message)"
            }
        }
    }

    # Ensure FEATURE_BROWSER_EMULATION is set to IE11 for Midas executables
    $femuHives = @(
        'HKLM:\SOFTWARE\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION'
    )
    $browserEmulationSet = $true
    foreach ($k in $femuHives) {
        try {
            if (-not (Test-Path $k)) { New-Item -Path $k -Force -ErrorAction Stop | Out-Null }
            Set-ItemProperty -Path $k -Name 'midas.exe' -Value 11001 -Type DWord -ErrorAction Stop
        }
        catch {
            $browserEmulationSet = $false
            $failures += "midas.exe browser emulation on '$k': $($_.Exception.Message)"
        }
    }

    if ($failures.Count -gt 0) {
        throw "One or more registry writes failed: $($failures -join '; ')"
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; MidasKeysPatched = $patched; BrowserEmulationSet = $browserEmulationSet }
} -ErrorAction Stop
