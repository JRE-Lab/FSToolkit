<#
.SYNOPSIS Install Dell Command | Update. Requires the installer MSI to be reachable at $SourcePath.
.NOTES
  Point $SourcePath to wherever your org stores the DCU installer package. We don't bundle Dell's MSI here.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [string]$SourcePath = '\\fileserver\software\Dell\Dell-Command-Update.exe'
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $SourcePath -ScriptBlock {
    param($src)
    if (-not (Test-Path $src)) { throw "Installer not found at $src. Edit scripts/maintenance/dell-command-install.ps1 to point at your location." }

    $local = "$env:TEMP\dcu-installer.exe"
    Copy-Item -Path $src -Destination $local -Force
    Write-Information "Running DCU installer silently..." -InformationAction Continue
    Start-Process -FilePath $local -ArgumentList '/S' -Wait -NoNewWindow

    $installed = Get-ItemProperty @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    ) -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like 'Dell Command*Update*' }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Installed    = [bool]$installed
        Version      = if ($installed) { $installed.DisplayVersion } else { $null }
    }
} -ErrorAction Stop
