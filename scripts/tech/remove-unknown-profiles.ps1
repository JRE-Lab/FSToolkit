<#
.SYNOPSIS Remove profile directories whose SID cannot be translated — orphans left by AD changes.
.NOTES
  A SID that fails to translate is only a genuine orphan when Active Directory is actually reachable.
  During a transient DC/secure-channel outage, VALID domain SIDs also fail to translate, so the naive
  "translate throws => delete" rule would destroy legitimate, possibly in-use profiles. This action
  therefore refuses to run when the secure channel is down, skips built-in and currently-loaded
  profiles, and only treats a definitive "identity not mapped" result as an orphan.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Guard: if the domain secure channel is broken/unreachable, unresolved SIDs cannot be trusted as
    # orphans — abort without deleting anything rather than risk wiping real profiles.
    $secureChannelOk = $false
    try { $secureChannelOk = Test-ComputerSecureChannel -ErrorAction Stop } catch { $secureChannelOk = $false }
    if (-not $secureChannelOk) {
        throw "Aborting: the domain controller / secure channel is not reachable, so unresolved SIDs cannot be trusted as orphans. No profiles were removed."
    }

    $plist = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    $removed = 0
    $skipped = 0

    Get-ChildItem $plist -ErrorAction SilentlyContinue | ForEach-Object {
        $sid = $_.PSChildName
        $profilePath = (Get-ItemProperty $_.PsPath -ErrorAction SilentlyContinue).ProfileImagePath

        # Only user account SIDs (S-1-5-21-...) can be orphans. Skip built-in/service SIDs entirely.
        if ($sid -notmatch '^S-1-5-21-') { return }

        # Skip profiles that are currently loaded (in use) — their hive is mounted under HKEY_USERS.
        if (Test-Path "Registry::HKEY_USERS\$sid") {
            Write-Warning "Skipping in-use (loaded) profile $sid ($profilePath)."
            $skipped++
            return
        }

        $isOrphan = $false
        try {
            $null = (New-Object System.Security.Principal.SecurityIdentifier($sid)).Translate([System.Security.Principal.NTAccount])
        }
        catch [System.Security.Principal.IdentityNotMappedException] {
            # Definitive: the SID does not map to any account -> genuine orphan.
            $isOrphan = $true
        }
        catch {
            # Any other failure (network/LSA transient) is NOT proof of an orphan — skip to be safe.
            Write-Warning "Could not resolve $sid ($($_.Exception.Message)); skipping (not treated as orphan)."
            $skipped++
            return
        }

        if ($isOrphan) {
            Write-Information "Orphan SID $sid -> removing profile $profilePath" -InformationAction Continue
            if ($profilePath -and (Test-Path $profilePath) -and $profilePath -like 'C:\Users\*') {
                Remove-Item -Path $profilePath -Recurse -Force -ErrorAction SilentlyContinue
            }
            Remove-Item -Path $_.PsPath -Recurse -Force -ErrorAction SilentlyContinue
            $removed++
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; OrphanProfilesRemoved = $removed; Skipped = $skipped }
} -ErrorAction Stop
