<#
.SYNOPSIS Uninstall Google Chrome for all users and remove residual profile folders.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Process -Name 'chrome' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    # Uninstall machine-wide Chrome
    $matched = Get-ItemProperty @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    ) -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like 'Google Chrome*' }
    $removed = 0
    foreach ($p in $matched) {
        $cmd = $p.UninstallString + ' --force-uninstall --system-level'
        & cmd /c "$cmd" | Out-Null
        $removed++
    }

    # Per-user Chrome (installed in Local\Google\Chrome)
    Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        $setup = Join-Path $_.FullName 'AppData\Local\Google\Chrome\Application'
        $versionDir = Get-ChildItem $setup -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($versionDir) {
            $uninstaller = Join-Path $versionDir.FullName 'Installer\setup.exe'
            if (Test-Path $uninstaller) {
                & $uninstaller --uninstall --force-uninstall --chrome | Out-Null
                $removed++
            }
        }
        # Remove cached profile dir
        $userData = Join-Path $_.FullName 'AppData\Local\Google\Chrome'
        if (Test-Path $userData) {
            Remove-Item $userData -Recurse -Force -ErrorAction SilentlyContinue
            # Count the profile-folder cleanup as removed work only if it was actually deleted.
            if (-not (Test-Path $userData)) { $removed++ }
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; ChromeComponentsRemoved = $removed }
} -ErrorAction Stop
