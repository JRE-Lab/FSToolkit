<#
.SYNOPSIS Append a site URL to the target user's Java exception.sites file.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$SiteUrl
)
$ErrorActionPreference = 'Stop'

# This action edits the PER-USER Java exception list
# (<profile>\AppData\LocalLow\Sun\Java\Deployment\security\exception.sites), so a target user is
# required. Without one there is no correct scope to write to -- fail clearly rather than silently
# writing the machine-wide list and reporting a false success.
if ([string]::IsNullOrWhiteSpace($UserName)) {
    throw "software.java-site-list edits a per-user Java exception list and requires a target user. Re-run with --user <name>."
}

Invoke-Command -ComputerName $ComputerName -ArgumentList $SiteUrl, $UserName -ScriptBlock {
    param($url, $userName)

    # The scriptblock runs as the connecting admin over WinRM, so $env:USERPROFILE / LocalLow would
    # resolve to the admin, not the target end user. Resolve the target user's SID and read their
    # profile directory from the machine-wide ProfileList so we write to THEIR exception list.
    try {
        $sid = (New-Object System.Security.Principal.NTAccount($userName)).Translate([System.Security.Principal.SecurityIdentifier]).Value
    } catch {
        throw "Cannot resolve user '$userName' on $env:COMPUTERNAME to a SID: $($_.Exception.Message)"
    }

    $profileKey = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid"
    if (-not (Test-Path $profileKey)) {
        throw "No profile found for user '$userName' (SID $sid) on $env:COMPUTERNAME; cannot locate their Java exception list."
    }
    $profilePath = (Get-ItemProperty -Path $profileKey -Name ProfileImagePath -ErrorAction Stop).ProfileImagePath

    $sitesFile = Join-Path $profilePath 'AppData\LocalLow\Sun\Java\Deployment\security\exception.sites'
    $dir = Split-Path $sitesFile
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

    $current = if (Test-Path $sitesFile) { @(Get-Content $sitesFile) } else { @() }
    if ($current -contains $url) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; UserName = $userName; Added = $false; Reason = 'Already present' }
    }
    $current + $url | Set-Content -Path $sitesFile -Encoding ASCII
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; UserName = $userName; Added = $true; SiteUrl = $url; TotalSites = ($current.Count + 1) }
} -ErrorAction Stop
