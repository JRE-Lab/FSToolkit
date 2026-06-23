<#
.SYNOPSIS
  Trigger Office Click-to-Run quick repair on a remote workstation.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [ValidateSet('x64', 'x86')]
    [string] $Architecture = 'x64'
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $Architecture -ScriptBlock {
    param($arch)

    $programFiles = if ($arch -eq 'x64') { $env:ProgramFiles } else { ${env:ProgramFiles(x86)} }
    $exe = Join-Path $programFiles 'Common Files\Microsoft Shared\ClickToRun\OfficeC2RClient.exe'

    if (-not (Test-Path $exe)) {
        throw "OfficeC2RClient.exe not found at $exe. Office $arch may not be installed."
    }

    Write-Information "Launching Office $arch quick repair..." -InformationAction Continue
    & $exe scenario=Repair platform=$arch culture=en-us RepairType=QuickRepair DisplayLevel=False

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Architecture = $arch
        Started      = $true
        Note         = 'Repair runs in background; completion takes 2-5 minutes.'
    }
} -ErrorAction Stop
