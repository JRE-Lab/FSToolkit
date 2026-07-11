<#
.SYNOPSIS Restart Workstation Functional Client (WFC) — kill RA1000/WFC and relaunch Big RED E.
.NOTES
  This is site-specific to your v9.4 implementation. Edit the process names / exe paths below
  to match your WFC installation. The original v9.4 script referenced:
    - RA1000.exe
    - WFC.exe
    - BigRedE.exe (or similar)

  Relaunch is performed via a transient *interactive* scheduled task so the WFC UI actually
  appears on the logged-on user's desktop. On a remote run the scriptblock executes in session 0
  (wsmprovhost) where a plain Start-Process would put the GUI on the invisible session-0 window
  station. 'Relaunched' is derived from a real post-check (a NEW relaunch process appearing),
  never merely from the exe existing on disk.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $UserName -ScriptBlock {
    param([string]$UserName)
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

    $launched = $false
    if (Test-Path $relaunchPath) {
        # The WFC UI must appear on the interactive end user's desktop. Because this scriptblock
        # runs in session 0 over WinRM, a bare Start-Process would launch on the non-interactive
        # session-0 window station (invisible orphan). Instead, run it via a one-shot scheduled
        # task with an Interactive principal scoped to the logged-on user. Prefer the supplied
        # target user, then fall back to the console user reported by the box.
        $consoleUser = $null
        try { $consoleUser = (Get-CimInstance Win32_ComputerSystem -ErrorAction Stop).UserName } catch { }
        $launchUser = $null
        if (-not [string]::IsNullOrWhiteSpace($UserName)) { $launchUser = $UserName }
        elseif (-not [string]::IsNullOrWhiteSpace($consoleUser)) { $launchUser = $consoleUser }

        if ([string]::IsNullOrWhiteSpace($launchUser)) {
            Write-Warning "No interactive user is logged on; cannot relaunch $relaunchPath on a visible desktop."
        }
        else {
            $procName  = [System.IO.Path]::GetFileNameWithoutExtension($relaunchPath)
            $beforeIds = @(Get-Process -Name $procName -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id)
            $taskName  = "FSToolkit_WFC_Relaunch_$([guid]::NewGuid().ToString('N'))"
            try {
                Write-Information "Relaunching $relaunchPath in ${launchUser}'s interactive session..." -InformationAction Continue
                $act  = New-ScheduledTaskAction -Execute $relaunchPath
                $prin = New-ScheduledTaskPrincipal -UserId $launchUser -LogonType Interactive -RunLevel Limited
                Register-ScheduledTask -TaskName $taskName -Action $act -Principal $prin -Force -ErrorAction Stop | Out-Null
                Start-ScheduledTask -TaskName $taskName -ErrorAction Stop
                # Post-check: confirm a NEW relaunch process actually appeared before claiming success.
                for ($i = 0; $i -lt 20 -and -not $launched; $i++) {
                    Start-Sleep -Milliseconds 500
                    $newProc = Get-Process -Name $procName -ErrorAction SilentlyContinue |
                               Where-Object { $beforeIds -notcontains $_.Id }
                    if ($newProc) { $launched = $true }
                }
                if (-not $launched) {
                    Write-Warning "Relaunch task ran but no new $procName process appeared (user '$launchUser' may not be interactively logged on)."
                }
            }
            catch {
                Write-Warning "Failed to relaunch $relaunchPath in ${launchUser}'s session: $($_.Exception.Message)"
            }
            finally {
                Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
            }
        }
    }
    else {
        Write-Warning "Relaunch executable not found: $relaunchPath (edit scripts/tech/wfc-restart.ps1)"
    }

    [pscustomobject]@{
        ComputerName    = $env:COMPUTERNAME
        ProcessesKilled = $killed
        Relaunched      = $launched
    }
} -ErrorAction Stop
