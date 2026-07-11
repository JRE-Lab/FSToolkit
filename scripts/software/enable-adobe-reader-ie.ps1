<#
.SYNOPSIS Re-enable Adobe Reader browser helper object in Internet Explorer.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $clsid = '{CA8A9780-280D-11CF-A24D-444553540000}'  # Adobe PDF Reader
    $bhoKeys = @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Browser Helper Objects\$clsid",
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\Browser Helper Objects\$clsid"
    )
    $bhoFound = 0
    $bhoEnabled = 0
    foreach ($k in $bhoKeys) {
        if (Test-Path $k) {
            $bhoFound++
            Set-ItemProperty -Path $k -Name 'NoExplorer' -Value 0 -Type DWord -ErrorAction SilentlyContinue
            # Verify the write actually took (denied writes are swallowed by SilentlyContinue).
            $val = (Get-ItemProperty -Path $k -Name 'NoExplorer' -ErrorAction SilentlyContinue).NoExplorer
            if ($null -ne $val -and [int]$val -eq 0) { $bhoEnabled++ }
        }
    }
    # Also flip the "EnabledPlugin" flag if locked
    $extKeys = @(
        'HKLM:\SOFTWARE\Microsoft\Internet Explorer\ApprovedExtensionsMigration',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Internet Explorer\ApprovedExtensionsMigration'
    )
    $extUpdated = 0
    foreach ($k in $extKeys) {
        if (Test-Path $k) {
            Set-ItemProperty -Path $k -Name $clsid -Value 0x01 -Type DWord -ErrorAction SilentlyContinue
            $ev = (Get-ItemProperty -Path $k -Name $clsid -ErrorAction SilentlyContinue).$clsid
            if ($null -ne $ev -and [int]$ev -eq 1) { $extUpdated++ }
        }
    }

    # Derive the result from what actually happened, not a hardcoded $true.
    $enabled = ($bhoEnabled -gt 0)
    if ($bhoFound -eq 0) {
        $message = 'Adobe Reader IE add-on (BHO) is not registered on this machine; nothing to enable.'
    } elseif ($enabled) {
        $message = "Enabled Adobe Reader IE add-on ($bhoEnabled of $bhoFound BHO key(s))."
    } else {
        $message = 'Adobe Reader BHO key(s) present but the NoExplorer write could not be verified (write likely denied / not elevated).'
    }

    [pscustomobject]@{
        ComputerName       = $env:COMPUTERNAME
        AdobeReaderEnabled = $enabled
        BhoKeysFound       = $bhoFound
        BhoKeysEnabled     = $bhoEnabled
        MigrationKeysSet   = $extUpdated
        Message            = $message
    }
} -ErrorAction Stop
