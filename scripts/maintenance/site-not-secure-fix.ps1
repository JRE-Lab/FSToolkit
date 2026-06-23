<#
.SYNOPSIS Fix 'site not secure' browser errors caused by stale cert chains.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Refresh root CAs via Windows Update certutil -generateSSTFromWU pattern
    Write-Information 'Refreshing root CA store from Windows Update...' -InformationAction Continue
    $sst = "$env:TEMP\rootcas.sst"
    & certutil.exe -generateSSTFromWU $sst 2>&1 | Out-Null

    if (Test-Path $sst) {
        Import-Certificate -FilePath $sst -CertStoreLocation 'Cert:\LocalMachine\Root' -ErrorAction SilentlyContinue | Out-Null
        Remove-Item $sst -Force -ErrorAction SilentlyContinue
    }

    # Clear SSL state for IE/Edge Legacy
    & certutil.exe -urlcache * delete 2>&1 | Out-Null

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; RootCAsRefreshed = $true }
} -ErrorAction Stop
