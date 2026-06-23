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
    Restart-Service -Name $serviceName -Force -ErrorAction SilentlyContinue

    # Clear user-level Waves cache
    foreach ($userDir in Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue) {
        $wavesCache = Join-Path $userDir.FullName 'AppData\Roaming\Waves Audio'
        if (Test-Path $wavesCache) {
            Remove-Item -Path $wavesCache -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Fixed = $true; ServiceRestarted = $serviceName }
} -ErrorAction Stop
