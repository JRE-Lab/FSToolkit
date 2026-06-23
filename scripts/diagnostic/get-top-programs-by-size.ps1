<#
.SYNOPSIS
  Top installed programs by EstimatedSize — "what's eating C:\ that I could uninstall?".
.NOTES
  Registry-sourced (HKLM uninstall hives, 32 + 64 bit). Never Win32_Product.
  EstimatedSize is stored in KB in the uninstall hive.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [int] $TopN = 25
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $TopN -ScriptBlock {
    param($TopN)

    $paths = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )

    Get-ItemProperty -Path $paths -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -and -not $_.SystemComponent -and $_.EstimatedSize -gt 0 } |
        Select-Object @{n='ComputerName';e={$env:COMPUTERNAME}},
                      DisplayName,
                      @{n='SizeMB';e={[math]::Round($_.EstimatedSize / 1024, 1)}},
                      @{n='SizeBytes';e={[int64]$_.EstimatedSize * 1024}},
                      Publisher,
                      DisplayVersion,
                      InstallDate |
        Sort-Object SizeBytes -Descending |
        Select-Object -First $TopN
} -ErrorAction Stop
