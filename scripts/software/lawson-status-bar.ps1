<#
.SYNOPSIS Apply Lawson status bar registry fix.
.NOTES
  SITE-SPECIFIC SCRIPT. The exact registry paths and values for Lawson vary by version.
  From the v9.4 original, the most common fix set StatusBar=1 under the Lawson user preferences key.
  Confirm the below matches your environment before running in production.

  The user preference lives in HKCU, but under WinRM the session runs as the connecting
  admin/service identity, so a raw HKCU write would land in the wrong hive and silently miss the
  logged-on end user. This script therefore resolves the target user's SID and writes the
  per-user value under HKEY_USERS\<sid> (loading their NTUSER.DAT hive if not already mounted).
  KeysPatched counts only writes that were verified to actually persist.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param($targetUser)

    # ===== CUSTOMIZE FOR YOUR LAWSON VERSION =====
    $valueName = 'StatusBar'
    $valueData = 1
    # Machine-wide keys (apply as-is under the elevated remoting context):
    $machineKeys = @(
        'HKLM:\SOFTWARE\Lawson\Portal',
        'HKLM:\SOFTWARE\WOW6432Node\Lawson\Portal'
    )
    # Per-user subkey (written under the target user's hive, not HKCU of the remoting account):
    $userSubKey = 'Software\Lawson\Portal'
    # =============================================

    # Set a DWORD value and confirm the write actually landed. Returns $true ONLY when the value
    # was really written — never on a swallowed access-denied / read-only-ACL error — so the
    # patched count reflects real changes rather than merely that the key existed.
    function Set-VerifiedDword([string]$path) {
        if (-not (Test-Path $path)) { return $false }
        try {
            Set-ItemProperty -Path $path -Name $valueName -Value $valueData -Type DWord -ErrorAction Stop
            $written = (Get-ItemProperty -Path $path -Name $valueName -ErrorAction Stop).$valueName
            if ($written -eq $valueData) {
                Write-Information "Set $path\$valueName = $valueData" -InformationAction Continue
                return $true
            }
            Write-Warning "Write to $path\$valueName did not persist (read back '$written')."
            return $false
        } catch {
            Write-Warning "Failed to set $path\$valueName : $($_.Exception.Message)"
            return $false
        }
    }

    $patched = 0

    foreach ($k in $machineKeys) {
        if (Set-VerifiedDword $k) { $patched++ }
    }

    # User-scoped fix (the documented 'most common fix'). Must target the END USER's hive, not the
    # admin/service identity the WinRM session authenticates as. Requires a target user to resolve
    # the correct hive; without one we cannot reach it and must not pretend to have applied it.
    if ($targetUser) {
        $sid = $null
        $hiveLoaded = $false
        try {
            $sid = (New-Object System.Security.Principal.NTAccount($targetUser)).Translate([System.Security.Principal.SecurityIdentifier]).Value
            if (-not (Test-Path "Registry::HKEY_USERS\$sid")) {
                $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction Stop).ProfileImagePath
                $hiveFile = Join-Path $profilePath 'NTUSER.DAT'
                $loadOutput = & reg.exe load "HKU\$sid" $hiveFile 2>&1
                if ($LASTEXITCODE -ne 0) {
                    throw "Failed to load registry hive '$hiveFile' for user '$targetUser' (reg.exe exit code $LASTEXITCODE): $loadOutput"
                }
                $hiveLoaded = $true
            }
            $userKey = "Registry::HKEY_USERS\$sid\$userSubKey"
            if (Set-VerifiedDword $userKey) { $patched++ }
        } catch {
            Write-Warning "Could not apply the user-scoped Lawson fix for '$targetUser': $($_.Exception.Message)"
        } finally {
            if ($hiveLoaded) {
                [gc]::Collect(); [gc]::WaitForPendingFinalizers()
                & reg.exe unload "HKU\$sid" | Out-Null
            }
        }
    } else {
        Write-Warning 'No target user supplied — the per-user Lawson StatusBar preference (HKCU) was not applied. Re-run with the user set.'
    }

    if ($patched -eq 0) {
        Write-Warning 'No Lawson registry keys found or patched — verify paths in script match your install.'
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; KeysPatched = $patched }
} -ErrorAction Stop
