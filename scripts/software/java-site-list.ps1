<#
.SYNOPSIS Append a site URL to Java's exception.sites file.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$SiteUrl
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $SiteUrl -ScriptBlock {
    param($url)
    $sitesFile = 'C:\Windows\Sun\Java\Deployment\exception.sites'
    $dir = Split-Path $sitesFile
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

    $current = if (Test-Path $sitesFile) { Get-Content $sitesFile } else { @() }
    if ($current -contains $url) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Added = $false; Reason = 'Already present' }
    }
    $current + $url | Set-Content -Path $sitesFile -Encoding ASCII
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Added = $true; SiteUrl = $url; TotalSites = ($current.Count + 1) }
} -ErrorAction Stop
