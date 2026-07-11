<#
.SYNOPSIS Apply Macess crypto/LDAP fix. Restart required after.
.NOTES
  SITE-SPECIFIC. The v9.4 original clears DPAPI key state + resets Macess config.
  Confirm paths below match your Macess installation before running.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # ===== CUSTOMIZE FOR YOUR MACESS INSTALL =====
    $macessConfigFiles = @(
        'C:\ProgramData\Macess\config.xml',
        'C:\ProgramData\Macess\crypto.dat'
    )
    $dpapiUserKeys = Join-Path $env:APPDATA 'Microsoft\Protect'
    # =============================================

    # Stop Macess-related services first so they release any open handles on the
    # config/crypto files. Otherwise a locked delete fails silently under
    # -ErrorAction SilentlyContinue and (previously) was still counted as cleared.
    $macessSvcs = Get-Service | Where-Object { $_.Name -like 'Macess*' }
    foreach ($s in $macessSvcs) {
        Write-Information "Stopping $($s.Name)..." -InformationAction Continue
        Stop-Service -Name $s.Name -Force -ErrorAction SilentlyContinue
    }

    $clearedFiles = 0
    foreach ($f in $macessConfigFiles) {
        if (Test-Path $f) {
            Write-Information "Clearing $f" -InformationAction Continue
            Remove-Item -Path $f -Force -ErrorAction SilentlyContinue
            # Count only files that were actually removed; verify with a post-check
            # so a swallowed (locked / ACL-denied) delete is not reported as a fix.
            if (-not (Test-Path $f)) {
                $clearedFiles++
            } else {
                Write-Warning "Failed to clear $f (still present after delete)"
            }
        }
    }

    # Restart (start) the Macess-related services we stopped
    foreach ($s in $macessSvcs) {
        Write-Information "Starting $($s.Name)..." -InformationAction Continue
        Start-Service -Name $s.Name -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ConfigFilesCleared = $clearedFiles
        ServicesRestarted  = $macessSvcs.Count
        RestartRequired    = $true
    }
} -ErrorAction Stop
