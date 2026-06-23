<#
.SYNOPSIS Apply Lawson status bar registry fix.
.NOTES
  SITE-SPECIFIC SCRIPT. The exact registry paths and values for Lawson vary by version.
  From the v9.4 original, the most common fix set StatusBar=1 under the Lawson user preferences key.
  Confirm the below matches your environment before running in production.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # ===== CUSTOMIZE FOR YOUR LAWSON VERSION =====
    $lawsonKeys = @(
        'HKCU:\Software\Lawson\Portal',
        'HKLM:\SOFTWARE\Lawson\Portal',
        'HKLM:\SOFTWARE\WOW6432Node\Lawson\Portal'
    )
    $valueName = 'StatusBar'
    $valueData = 1
    # =============================================

    $patched = 0
    foreach ($k in $lawsonKeys) {
        if (Test-Path $k) {
            Set-ItemProperty -Path $k -Name $valueName -Value $valueData -Type DWord -ErrorAction SilentlyContinue
            $patched++
            Write-Information "Set $k\$valueName = $valueData" -InformationAction Continue
        }
    }

    if ($patched -eq 0) {
        Write-Warning 'No Lawson registry keys found — verify paths in script match your install.'
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; KeysPatched = $patched }
} -ErrorAction Stop
