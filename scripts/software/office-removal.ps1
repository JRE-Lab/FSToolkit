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
        Write-Information 'Removing Office C2R...' -InformationAction Continue
        & $c2rBase scenario=uninstall platform=x64 culture=en-us DisplayLevel=False
        $removed++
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
                $cmd = $_.UninstallString -replace '/I', '/X' -replace ' /i', ' /x'
                Write-Information "Uninstalling $($_.DisplayName)..." -InformationAction Continue
                & cmd /c "$cmd /qn /norestart" | Out-Null
                $removed++
            }
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ProductsRemoved = $removed
        Recommendation = 'Run Microsoft SaRA (support.microsoft.com/en-us/office/sara) for full cleanup.'
    }
} -ErrorAction Stop
