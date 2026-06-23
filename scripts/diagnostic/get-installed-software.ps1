<#
.SYNOPSIS
  Enumerate installed software from both 32-bit and 64-bit uninstall registry keys.
.NOTES
  Queries HKLM only — HKCU per-user installs are skipped because we'd need user context.
  Registry is way faster and more accurate than Win32_Product (which triggers MSI reconfig on read).
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $paths = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )

    Get-ItemProperty -Path $paths -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -and -not $_.SystemComponent } |
        Select-Object @{n='ComputerName';e={$env:COMPUTERNAME}},
                      DisplayName,
                      DisplayVersion,
                      Publisher,
                      InstallDate,
                      @{n='UninstallString';e={$_.UninstallString}} |
        Sort-Object DisplayName
} -ErrorAction Stop
