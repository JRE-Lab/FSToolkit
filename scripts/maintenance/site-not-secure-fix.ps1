<#
.SYNOPSIS Fix 'site not secure' browser errors caused by stale cert chains.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Refresh root CAs via Windows Update certutil -generateSSTFromWU pattern
    Write-Information 'Refreshing root CA store from Windows Update...' -InformationAction Continue
    $sst = "$env:TEMP\rootcas.sst"
    $refreshed = $false
    & certutil.exe -generateSSTFromWU $sst 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "certutil -generateSSTFromWU failed with exit code $LASTEXITCODE; root CA store was not refreshed."
    }

    if (Test-Path $sst) {
        try {
            Import-Certificate -FilePath $sst -CertStoreLocation 'Cert:\LocalMachine\Root' -ErrorAction Stop | Out-Null
            $refreshed = $true
        }
        catch {
            Remove-Item $sst -Force -ErrorAction SilentlyContinue
            throw "Failed to import refreshed root CAs from '$sst': $($_.Exception.Message)"
        }
        Remove-Item $sst -Force -ErrorAction SilentlyContinue
    }
    else {
        throw "certutil reported success but the SST file '$sst' was not created; root CA store was not refreshed."
    }

    # Clear SSL state for IE/Edge Legacy
    & certutil.exe -urlcache * delete 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "certutil -urlcache delete failed with exit code $LASTEXITCODE; SSL state was not cleared."
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; RootCAsRefreshed = $refreshed }
} -ErrorAction Stop
