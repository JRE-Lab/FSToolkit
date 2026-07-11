<#
.SYNOPSIS Repair Waves MaxxAudio Pro for Dell headset audio issues.
.NOTES
  SITE-SPECIFIC. The typical fix is to re-register WavesSysSvc and reset user audio profiles.
  Adjust service name if your installation differs.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # ===== CUSTOMIZE =====
    $serviceName = 'WavesSysSvc'
    # =====================

    $svc = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if (-not $svc) {
        Write-Warning "$serviceName not found — Waves MaxxAudio not installed or differently named."
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Fixed = $false; Reason = 'Service not found' }
    }

    Write-Information "Restarting $serviceName..." -InformationAction Continue
    Restart-Service -Name $serviceName -Force -ErrorAction SilentlyContinue -ErrorVariable restartError

    # Verify the restart actually succeeded. -ErrorAction SilentlyContinue swallows the
    # non-terminating errors Restart-Service emits on a hung/access-denied service, so a
    # failed restart must NOT be reported as a fix. Re-query the service and confirm it is Running.
    $svcAfter = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    $restarted = ($null -ne $svcAfter) -and ($svcAfter.Status -eq 'Running')

    # Clear user-level Waves cache
    foreach ($userDir in Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue) {
        $wavesCache = Join-Path $userDir.FullName 'AppData\Roaming\Waves Audio'
        if (Test-Path $wavesCache) {
            Remove-Item -Path $wavesCache -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    if ($restarted) {
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Fixed = $true; ServiceRestarted = $serviceName }
    }
    else {
        $reason = if ($restartError) {
            ($restartError | Select-Object -First 1).ToString()
        }
        else {
            $status = if ($svcAfter) { $svcAfter.Status } else { 'not present' }
            "Service '$serviceName' did not reach Running state after restart (status: $status)."
        }
        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Fixed = $false; ServiceRestarted = $serviceName; Reason = $reason }
    }
} -ErrorAction Stop
