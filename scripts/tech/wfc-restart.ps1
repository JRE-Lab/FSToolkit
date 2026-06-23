<#
.SYNOPSIS Restart Workstation Functional Client (WFC) — kill RA1000/WFC and relaunch Big RED E.
.NOTES
  This is site-specific to your v9.4 implementation. Edit the process names / exe paths below
  to match your WFC installation. The original v9.4 script referenced:
    - RA1000.exe
    - WFC.exe
    - BigRedE.exe (or similar)
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # ===== CUSTOMIZE FOR YOUR ENVIRONMENT =====
    $processesToKill = @('RA1000','WFC','WFC32','WFC64')
    $relaunchPath    = 'C:\Program Files (x86)\WFC\BigRedE.exe'   # EDIT THIS
    # ==========================================

    $killed = 0
    foreach ($p in $processesToKill) {
        Get-Process -Name $p -ErrorAction SilentlyContinue | ForEach-Object {
            Write-Information "Stopping $($_.Name) (PID $($_.Id))" -InformationAction Continue
            Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
            $killed++
        }
    }

    Start-Sleep -Seconds 2

    if (Test-Path $relaunchPath) {
        Write-Information "Relaunching $relaunchPath..." -InformationAction Continue
        Start-Process -FilePath $relaunchPath
    } else {
        Write-Warning "Relaunch executable not found: $relaunchPath (edit scripts/tech/wfc-restart.ps1)"
    }

    [pscustomobject]@{
        ComputerName   = $env:COMPUTERNAME
        ProcessesKilled = $killed
        Relaunched      = (Test-Path $relaunchPath)
    }
} -ErrorAction Stop
