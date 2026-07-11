<#
.SYNOPSIS Uninstall Microsoft Teams (classic + new Teams).
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Process -Name 'Teams','ms-teams' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    $removed = 0

    # Machine-Wide Installer
    $mwi = Get-ItemProperty @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    ) -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like 'Teams Machine-Wide*' -or $_.DisplayName -like 'Microsoft Teams*' }
    foreach ($p in $mwi) {
        $cmd = $p.UninstallString -replace '/I','/X' -replace ' /i',' /x'
        Write-Information "Uninstalling $($p.DisplayName)..." -InformationAction Continue
        & cmd /c "$cmd /qn /norestart" | Out-Null
        if ($LASTEXITCODE -eq 0 -or $LASTEXITCODE -eq 3010) { $removed++ }
    }

    # Per-user (classic) install
    Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        $updater = Join-Path $_.FullName 'AppData\Local\Microsoft\Teams\Update.exe'
        if (Test-Path $updater) {
            Write-Information "Per-user uninstall for $($_.Name)..." -InformationAction Continue
            & $updater --uninstall -s | Out-Null
            $updaterExit = $LASTEXITCODE
            Remove-Item -Path (Join-Path $_.FullName 'AppData\Local\Microsoft\Teams') -Recurse -Force -ErrorAction SilentlyContinue
            if ($updaterExit -eq 0) { $removed++ }
        }
    }

    # New Teams (Store app) for all users
    Get-AppxPackage -AllUsers -Name 'MSTeams' -ErrorAction SilentlyContinue | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue
    Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -eq 'MSTeams' } |
        Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; ComponentsRemoved = $removed }
} -ErrorAction Stop
