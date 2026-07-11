<#
.SYNOPSIS Lower service + app timeout values for faster shutdowns.
.NOTES
  WaitToKillServiceTimeout is a machine-wide HKLM value.
  HungAppTimeout / WaitToKillAppTimeout / AutoEndTasks are PER-USER values that live in the
  target user's NTUSER.DAT (Control Panel\Desktop). They must NOT be written through HKCU:,
  which under WinRM resolves to the technician/admin session, not the logged-in end user.
  We scope those writes to the target user's hive (loading it from ProfileList if the user
  is not currently logged in) and derive ShutdownTweaked from whether the writes actually
  succeeded, never a hardcoded $true.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    param($targetUser)

    # reg.exe load/unload return non-zero for expected cases handled below via $LASTEXITCODE; on the
    # loopback in-process path this inherits Stop + PS7's default $PSNativeCommandUseErrorActionPreference
    # =$true, which would throw before our check and leak the loaded hive. Disable it here.
    $PSNativeCommandUseErrorActionPreference = $false

    $result = [ordered]@{
        ComputerName      = $env:COMPUTERNAME
        TargetUser        = $null
        ServiceTimeoutSet = $false
        UserTimeoutsSet   = $false
        ShutdownTweaked   = $false
    }

    # --- Machine-wide: WaitToKillServiceTimeout (HKLM, correct as-is) ---
    try {
        Set-ItemProperty -Path 'HKLM:\SYSTEM\CurrentControlSet\Control' -Name 'WaitToKillServiceTimeout' -Value '2000' -ErrorAction Stop
        $result.ServiceTimeoutSet = $true
    } catch {
        Write-Warning "Failed to set WaitToKillServiceTimeout: $($_.Exception.Message)"
    }

    # --- Per-user: resolve the target end user (never HKCU, which is the WinRM/admin context) ---
    $userName = $targetUser
    if (-not $userName) {
        # Fallback: whoever is interactively logged in.
        $userName = Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction SilentlyContinue |
                    Select-Object -ExpandProperty UserName
    }

    if ($userName) {
        $result.TargetUser = $userName

        $sid = $null
        try {
            $sid = (New-Object System.Security.Principal.NTAccount($userName)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        } catch {
            Write-Warning "Could not resolve SID for user '$userName': $($_.Exception.Message)"
        }

        if ($sid) {
            $baseKey    = "Registry::HKEY_USERS\$sid"
            $hiveLoaded = $false

            if (-not (Test-Path $baseKey)) {
                # User not logged in -> load their NTUSER.DAT from ProfileList.
                $profilePath = (Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid" -ErrorAction SilentlyContinue).ProfileImagePath
                $ntUser = if ($profilePath) { Join-Path $profilePath 'NTUSER.DAT' } else { $null }
                if ($ntUser -and (Test-Path $ntUser)) {
                    & reg.exe load "HKU\$sid" "$ntUser" | Out-Null
                    if ($LASTEXITCODE -eq 0) {
                        $hiveLoaded = $true
                    } else {
                        Write-Warning "reg load failed for '$userName' ($sid), exit $LASTEXITCODE."
                    }
                } else {
                    Write-Warning "NTUSER.DAT not found for user '$userName'."
                }
            }

            if (Test-Path $baseKey) {
                $deskKey = "$baseKey\Control Panel\Desktop"
                try {
                    if (-not (Test-Path $deskKey)) { New-Item -Path $deskKey -Force -ErrorAction Stop | Out-Null }
                    Set-ItemProperty -Path $deskKey -Name 'HungAppTimeout'       -Value '2000' -ErrorAction Stop
                    Set-ItemProperty -Path $deskKey -Name 'WaitToKillAppTimeout' -Value '2000' -ErrorAction Stop
                    Set-ItemProperty -Path $deskKey -Name 'AutoEndTasks'         -Value '1'    -ErrorAction Stop
                    $result.UserTimeoutsSet = $true
                } catch {
                    Write-Warning "Failed to set per-user shutdown timeouts for '$userName': $($_.Exception.Message)"
                }
            }

            if ($hiveLoaded) {
                # Release handles before unloading, or reg unload fails with "being used by another process".
                [gc]::Collect()
                [gc]::WaitForPendingFinalizers()
                & reg.exe unload "HKU\$sid" | Out-Null
                if ($LASTEXITCODE -ne 0) { Write-Warning "reg unload failed for '$userName' ($sid), exit $LASTEXITCODE." }
            }
        }
    } else {
        Write-Warning 'No target user supplied and no interactive user detected; per-user shutdown timeouts were not changed.'
    }

    # Derive the outcome from the ACTUAL writes, never a hardcoded $true.
    $result.ShutdownTweaked = ($result.ServiceTimeoutSet -and $result.UserTimeoutsSet)
    [pscustomobject]$result
} -ArgumentList $UserName -ErrorAction Stop
