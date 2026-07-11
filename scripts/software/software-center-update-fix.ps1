<#
.SYNOPSIS Clear failed updates in Software Center and retry evaluation.
.NOTES
  Emits { ComputerName, CacheCleared, HistoryReset, CyclesTriggered }. Every flag is derived
  from the ACTUAL outcome of its step, never hardcoded. If the ConfigMgr (SCCM) client is not
  installed on the target the action fails clearly instead of reporting a false success.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $ErrorActionPreference = 'Stop'

    # This action is meaningless without the ConfigMgr (SCCM) client. Fail clearly rather than
    # silently reporting CacheCleared/HistoryReset=$true when there is nothing to remediate.
    $ccm = Get-Service -Name ccmexec -ErrorAction SilentlyContinue
    if (-not $ccm) {
        throw "ConfigMgr client (ccmexec) is not installed on $env:COMPUTERNAME; nothing to remediate."
    }

    # The cache-clear COM API is serviced by ccmexec, so the service must be running for it to work.
    if ($ccm.Status -ne 'Running') {
        Start-Service -Name ccmexec -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 3
    }

    # Clear the client cache through the supported UIResourceMgr COM API. This deletes the on-disk
    # content AND decrements the WMI CacheInfoEx accounting in step, keeping the cache-size cap
    # consistent. The old raw Remove-Item on %windir%\ccmcache orphaned that WMI index (which is
    # NOT rebuilt by a ccmexec restart), so the client could report a full cache over an empty disk
    # and fail subsequent downloads. Elements referenced by an in-progress deployment are skipped by
    # the API, which is the safe behavior. CacheCleared reflects whether the enumeration completed.
    $cacheCleared = $false
    $elementsDeleted = 0
    $resman = $null
    try {
        $resman = New-Object -ComObject 'UIResource.UIResourceMgr'
        $cacheInfo = $resman.GetCacheInfo()
        foreach ($element in @($cacheInfo.GetCacheElements())) {
            try {
                $cacheInfo.DeleteCacheElement($element.CacheElementID)
                $elementsDeleted++
            } catch {
                Write-Warning "Could not delete cache element $($element.CacheElementID): $($_.Exception.Message)"
            }
        }
        $cacheCleared = $true
        Write-Information "Cleared $elementsDeleted cache element(s)." -InformationAction Continue
    } catch {
        Write-Warning "Cache clear via UIResourceMgr failed: $($_.Exception.Message)"
    } finally {
        if ($resman) { [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($resman) }
    }

    # Restart the agent to clear any wedged in-memory state, then re-evaluate below.
    try {
        Restart-Service -Name ccmexec -Force -ErrorAction Stop
        Start-Sleep -Seconds 3
    } catch {
        Write-Warning "Could not restart ccmexec: $($_.Exception.Message)"
    }

    # NOTE: the previous version deleted the ENTIRE 'Execution History' registry key. That wipes the
    # run record of ALL mandatory Package/Program deployments and forces them to re-run (re-installs,
    # scripts, reboots) far beyond the one stuck Software Center update. Execution History is a legacy
    # Package/Program construct unrelated to Software Updates, and this action has no per-deployment
    # target to scope the reset to, so the destructive whole-key delete is intentionally NOT performed.
    # Cache clear + the re-evaluation cycles below are the correct remediation for a stuck update.
    $historyReset = $false

    # Trigger Software Updates Scan + Deployment Evaluation; record only cycles that fire cleanly.
    $cycles = New-Object System.Collections.Generic.List[string]
    $schedules = @(
        @{ Name = 'UpdateScan';       Id = '{00000000-0000-0000-0000-000000000113}' }
        @{ Name = 'UpdateDeployment'; Id = '{00000000-0000-0000-0000-000000000108}' }
    )
    foreach ($s in $schedules) {
        try {
            Invoke-CimMethod -Namespace 'root\ccm' -ClassName 'SMS_Client' -MethodName 'TriggerSchedule' `
                -Arguments @{ sScheduleID = $s.Id } -ErrorAction Stop | Out-Null
            $cycles.Add($s.Name)
        } catch {
            Write-Warning "Could not trigger $($s.Name) cycle: $($_.Exception.Message)"
        }
    }

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        CacheCleared    = $cacheCleared
        HistoryReset    = $historyReset
        CyclesTriggered = ($cycles -join ', ')
    }

    # If the client is present but nothing actually worked, fail instead of reporting a hollow success.
    if (-not $cacheCleared -and $cycles.Count -eq 0) {
        throw "ConfigMgr remediation failed on ${env:COMPUTERNAME}: cache clear and update re-evaluation both failed."
    }
} -ErrorAction Stop
