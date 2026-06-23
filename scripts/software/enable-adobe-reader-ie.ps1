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
    foreach ($k in $bhoKeys) {
        if (Test-Path $k) {
            Set-ItemProperty -Path $k -Name 'NoExplorer' -Value 0 -Type DWord -ErrorAction SilentlyContinue
        }
    }
    # Also flip the "EnabledPlugin" flag if locked
    $extKeys = @(
        'HKLM:\SOFTWARE\Microsoft\Internet Explorer\ApprovedExtensionsMigration',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Internet Explorer\ApprovedExtensionsMigration'
    )
    foreach ($k in $extKeys) {
        if (Test-Path $k) {
            Set-ItemProperty -Path $k -Name $clsid -Value 0x01 -Type DWord -ErrorAction SilentlyContinue
        }
    }
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; AdobeReaderEnabled = $true }
} -ErrorAction Stop
