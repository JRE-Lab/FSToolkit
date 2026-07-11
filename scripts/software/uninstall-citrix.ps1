<#
.SYNOPSIS Uninstall Citrix Receiver / Workspace.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $patterns = 'Citrix Workspace*', 'Citrix Receiver*', 'Citrix Online*'
    $total = 0
    $failed = 0
    foreach ($pattern in $patterns) {
        $matched = Get-ItemProperty @(
            'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
        ) -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like $pattern -and $_.UninstallString }

        foreach ($p in $matched) {
            Write-Information "Uninstalling $($p.DisplayName)" -InformationAction Continue
            $uninstall = $p.UninstallString
            if ($uninstall -match 'msiexec') {
                # MSI uninstall: convert install (/I) to uninstall (/X) and add silent/no-restart MSI switches.
                $cmd = $uninstall -replace '/I','/X' -replace ' /i',' /x'
                & cmd /c "$cmd /qn /norestart" | Out-Null
            }
            else {
                # Non-MSI EXE uninstall. Modern Citrix Workspace/Receiver uninstalls via
                # TrolleyExpress.exe, whose UninstallString ("...\TrolleyExpress.exe" /uninstall
                # /cleanup) shows an interactive GUI unless /silent is supplied. In the
                # non-interactive WinRM (session 0) context no one can click it, so the process
                # would block forever. Append /silent for TrolleyExpress when it is not already
                # present; run other vendor strings as-is.
                if ($uninstall -match 'TrolleyExpress' -and $uninstall -notmatch '(?i)/silent') {
                    & cmd /c "$uninstall /silent" | Out-Null
                }
                else {
                    & cmd /c "$uninstall" | Out-Null
                }
            }
            # MSI exit code 3010 = success, reboot required.
            if ($LASTEXITCODE -eq 0 -or $LASTEXITCODE -eq 3010) {
                $total++
            }
            else {
                $failed++
                Write-Warning "Failed to uninstall $($p.DisplayName) (exit code $LASTEXITCODE)."
            }
        }
    }

    # Residual cleanup — only when every uninstall succeeded. If any product failed to
    # uninstall it is still registered in Add/Remove Programs, so deleting its files here
    # would leave a corrupt half-removed install that can't be repaired or re-uninstalled.
    if ($failed -eq 0) {
        foreach ($f in @('C:\Program Files\Citrix','C:\Program Files (x86)\Citrix','C:\ProgramData\Citrix')) {
            if (Test-Path $f) { Remove-Item -Path $f -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; CitrixComponentsRemoved = $total }

    if ($failed -gt 0) {
        throw "$failed Citrix component(s) failed to uninstall on $env:COMPUTERNAME."
    }
} -ErrorAction Stop
