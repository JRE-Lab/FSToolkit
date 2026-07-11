<#
.SYNOPSIS Uninstall Cisco Webex completely.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Process -Name 'Webex*','CiscoCollabHost*','atmgr*' -ErrorAction SilentlyContinue |
        Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    $matched = Get-ItemProperty @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    ) -ErrorAction SilentlyContinue |
    Where-Object { ($_.DisplayName -like 'Webex*' -or $_.DisplayName -like 'Cisco Webex*') -and $_.UninstallString }

    $removed = 0
    foreach ($p in $matched) {
        $cmd = $p.UninstallString -replace '/I','/X' -replace ' /i',' /x'
        Write-Information "Uninstalling $($p.DisplayName)" -InformationAction Continue
        & cmd /c "$cmd /qn /norestart" | Out-Null
        $code = $LASTEXITCODE
        # Count only actual successes: 0 = success, 3010 = success/reboot required, 1641 = success/reboot initiated
        if ($code -eq 0 -or $code -eq 3010 -or $code -eq 1641) { $removed++ }
    }

    # Remove leftover per-user data
    Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        foreach ($sub in @('AppData\Local\WebEx','AppData\Roaming\Cisco Webex')) {
            $path = Join-Path $_.FullName $sub
            if (Test-Path $path) { Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; WebexComponentsRemoved = $removed }
} -ErrorAction Stop
