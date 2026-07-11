<#
.SYNOPSIS Remove stale DISPLAY entries so Windows re-detects monitors cleanly.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # pnputil returns non-zero for benign cases (reboot-pending 3010, unsupported on old builds) which
    # we handle via $LASTEXITCODE. On the loopback in-process path this inherits $ErrorActionPreference
    # ='Stop', and PS7 defaults $PSNativeCommandUseErrorActionPreference=$true, which would promote that
    # to a terminating error and skip the registry fallback. Disable it here.
    $PSNativeCommandUseErrorActionPreference = $false

    # Identify STALE (ghost) monitors by real device-presence, not by a cached-EDID heuristic.
    # The old logic treated "no EDID value under Device Parameters" as stale — but active displays
    # attached via VGA/KVM/adapters/projectors/virtual drivers often don't cache EDID, so it deleted
    # LIVE monitors and left true ghosts (which keep their cached EDID) behind. Get-PnpDevice.Present
    # is the correct signal: $false == the device is remembered but not currently attached.
    $ghosts = @(Get-PnpDevice -Class Monitor -ErrorAction SilentlyContinue | Where-Object { $_.Present -eq $false })
    if ($ghosts.Count -eq 0) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; MonitorsRemoved = 0 }
    }

    $removed = 0
    $failed = 0
    foreach ($g in $ghosts) {
        Write-Information "Removing stale (non-present) monitor $($g.InstanceId)" -InformationAction Continue
        $key = "HKLM:\SYSTEM\CurrentControlSet\Enum\$($g.InstanceId)"
        try {
            # Prefer the supported PnP removal; fall back to the Enum registry key if pnputil is absent.
            $null = & pnputil.exe /remove-device "$($g.InstanceId)" 2>&1
            $pnpExit = $LASTEXITCODE
            if (Test-Path $key) { Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue }
            # Success when pnputil succeeded (0) or scheduled the removal pending reboot (3010), or the
            # Enum registry key is gone. Avoids the finicky re-query that reports reboot-pending ghosts
            # as failures.
            if ($pnpExit -eq 0 -or $pnpExit -eq 3010 -or -not (Test-Path $key)) {
                $removed++
            } else {
                $failed++
                Write-Warning "Monitor $($g.InstanceId) could not be removed (pnputil exit $pnpExit)."
            }
        } catch {
            $failed++
            Write-Warning "Failed to remove monitor $($g.InstanceId): $($_.Exception.Message)"
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; MonitorsRemoved = $removed }

    if ($failed -gt 0) {
        throw "Failed to remove $failed stale monitor entr$(if ($failed -eq 1) { 'y' } else { 'ies' }) (removed $removed)."
    }
} -ErrorAction Stop
