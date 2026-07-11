<#
.SYNOPSIS Remove all traces of Ambir scanner software.
.NOTES Edit paths below if your Ambir install used non-default locations.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $searchPatterns = 'Ambir*', 'AmbirScan*'

    # Uninstall everything matching
    $hives = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )
    $uninstalled = 0
    foreach ($h in $hives) {
        Get-ItemProperty -Path $h -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayName -like 'Ambir*' } |
            ForEach-Object {
                if ($_.UninstallString) {
                    Write-Information "Uninstalling: $($_.DisplayName)" -InformationAction Continue
                    $cmd = $_.UninstallString
                    if ($cmd -match '^msiexec') {
                        $cmd = $cmd -replace '/I', '/X' -replace ' /i', ' /x'
                        & cmd /c "$cmd /qn /norestart" | Out-Null
                    } else {
                        & cmd /c "$cmd /S /silent /quiet" | Out-Null
                    }
                    $uninstalled++
                }
            }
    }

    # Clean files
    $folders = @(
        'C:\Program Files\Ambir',
        'C:\Program Files (x86)\Ambir',
        'C:\ProgramData\Ambir'
    )
    $removed = 0
    foreach ($f in $folders) {
        if (Test-Path $f) {
            Remove-Item -Path $f -Recurse -Force -ErrorAction SilentlyContinue
            # Only count folders that are actually gone; a locked/residual file
            # leaves the folder behind, and -ErrorAction SilentlyContinue would
            # otherwise swallow the error and over-report the count.
            if (Test-Path $f) {
                Write-Warning "Failed to fully remove: $f (in use or access denied)"
            } else {
                $removed++
            }
        }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Uninstalled = $uninstalled; FoldersRemoved = $removed }
} -ErrorAction Stop
