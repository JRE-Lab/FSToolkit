<#
.SYNOPSIS Uninstall Citrix Receiver / Workspace.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $patterns = 'Citrix Workspace*', 'Citrix Receiver*', 'Citrix Online*'
    $total = 0
    foreach ($pattern in $patterns) {
        $matched = Get-ItemProperty @(
            'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
        ) -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like $pattern -and $_.UninstallString }

        foreach ($p in $matched) {
            Write-Information "Uninstalling $($p.DisplayName)" -InformationAction Continue
            $cmd = $p.UninstallString -replace '/I','/X' -replace ' /i',' /x'
            & cmd /c "$cmd /qn /norestart" | Out-Null
            $total++
        }
    }

    # Residual cleanup
    foreach ($f in @('C:\Program Files\Citrix','C:\Program Files (x86)\Citrix','C:\ProgramData\Citrix')) {
        if (Test-Path $f) { Remove-Item -Path $f -Recurse -Force -ErrorAction SilentlyContinue }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; CitrixComponentsRemoved = $total }
} -ErrorAction Stop
