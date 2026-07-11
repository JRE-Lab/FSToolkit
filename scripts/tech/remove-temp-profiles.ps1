<#
.SYNOPSIS Remove TEMP user profiles from both filesystem and ProfileList registry.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $removed = 0
    $failures = @()
    # Find profiles under C:\Users\ that look like TEMP (Windows creates TEMP, TEMP.domain, TEMP.001 etc when profile load fails)
    Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^TEMP(\.[^.]+)*$' } |
        ForEach-Object {
            Write-Information "Removing $($_.FullName)" -InformationAction Continue
            try {
                # Only count as removed when the deletion actually succeeds
                Remove-Item -Path $_.FullName -Recurse -Force -ErrorAction Stop
                $removed++
            }
            catch {
                $failures += [pscustomobject]@{ Path = $_.FullName; Error = $_.Exception.Message }
            }
        }

    # Clean stale ProfileList entries pointing to TEMP paths
    $plist = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    Get-ChildItem $plist -ErrorAction SilentlyContinue | ForEach-Object {
        $p = (Get-ItemProperty $_.PsPath).ProfileImagePath
        if ($p -and $p -match 'C:\\Users\\TEMP(\.[^.]+)*$') {
            Write-Information "Removing registry entry $($_.PSChildName)" -InformationAction Continue
            Remove-Item -Path $_.PsPath -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    # Emit the truthful result before surfacing any failure
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; TempProfilesRemoved = $removed }

    # If any targeted profile failed to delete, surface it so the action reports Failed
    if ($failures.Count -gt 0) {
        $detail = ($failures | ForEach-Object { "$($_.Path): $($_.Error)" }) -join '; '
        throw "Failed to remove $($failures.Count) TEMP profile(s): $detail"
    }
} -ErrorAction Stop
