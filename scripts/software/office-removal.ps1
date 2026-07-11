<#
.SYNOPSIS Remove Office (C2R + MSI) from the target. For a complete removal, follow up with SaRA.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $removed = 0

    # Click-to-Run path
    $c2rBase = "$env:ProgramFiles\Common Files\Microsoft Shared\ClickToRun\OfficeC2RClient.exe"
    if (Test-Path $c2rBase) {
        # Match the installed architecture instead of assuming x64 — a hardcoded
        # platform=x64 silently removes nothing on a 32-bit (x86) C2R install.
        $platform = 'x64'
        try {
            $cfg = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration' -ErrorAction Stop
            if ($cfg.Platform) { $platform = $cfg.Platform }
        } catch { }
        Write-Information "Removing Office C2R (platform=$platform)..." -InformationAction Continue
        & $c2rBase scenario=uninstall platform=$platform culture=en-us DisplayLevel=False
        # Only count it when the client did not report a failing exit code. The C2R
        # client launches the removal asynchronously and may leave $LASTEXITCODE unset,
        # so treat null/0 as launched-OK and only a definite non-zero code as failure.
        if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) {
            Write-Warning "Office C2R uninstall returned exit code $LASTEXITCODE"
        } else {
            $removed++
        }
        Start-Sleep -Seconds 5
    }

    # MSI-based Office — iterate uninstall hive
    $hives = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )
    foreach ($h in $hives) {
        Get-ItemProperty -Path $h -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayName -match 'Microsoft Office' -and $_.UninstallString } |
            ForEach-Object {
                $uninstall = $_.UninstallString
                # Only genuine MSI entries are handled here. Click-to-Run ARP entries have an
                # UninstallString of OfficeClickToRun.exe (not msiexec); the /I->/X rewrite is a
                # no-op and the appended /qn /norestart switches are invalid for it, so running it
                # accomplishes nothing yet would inflate the count. C2R is already handled above.
                if ($uninstall -notmatch 'msiexec') {
                    Write-Information "Skipping non-MSI Office entry '$($_.DisplayName)' (Click-to-Run handled separately)." -InformationAction Continue
                    return
                }
                $cmd = $uninstall -replace '/I', '/X' -replace ' /i', ' /x'
                Write-Information "Uninstalling $($_.DisplayName)..." -InformationAction Continue
                & cmd /c "$cmd /qn /norestart" | Out-Null
                # msiexec: 0 = success, 3010 = success/reboot required, 1641 = success/rebooting.
                # Only count an entry when the uninstall actually reported success.
                if ($LASTEXITCODE -eq 0 -or $LASTEXITCODE -eq 3010 -or $LASTEXITCODE -eq 1641) {
                    $removed++
                } else {
                    Write-Warning "Uninstall of '$($_.DisplayName)' failed (exit code $LASTEXITCODE)."
                }
            }
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ProductsRemoved = $removed
        Recommendation = 'Run Microsoft SaRA (support.microsoft.com/en-us/office/sara) for full cleanup.'
    }
} -ErrorAction Stop
