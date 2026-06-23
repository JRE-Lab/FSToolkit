<#
.SYNOPSIS Trigger Dell Command | Update CLI to scan + apply driver updates.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [ValidateSet('All','Audio','Network','Video','BIOS')]
    [string]$Category = 'All'
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $Category -ScriptBlock {
    param($cat)

    $dcuExe = @(
        "$env:ProgramFiles\Dell\CommandUpdate\dcu-cli.exe",
        "${env:ProgramFiles(x86)}\Dell\CommandUpdate\dcu-cli.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1

    if (-not $dcuExe) { throw 'Dell Command|Update CLI not found. Run maint.dell-command-install first.' }

    $typeArg = switch ($cat) {
        'All'     { '' }
        'Audio'   { '-updateType=audio' }
        'Network' { '-updateType=network' }
        'Video'   { '-updateType=video' }
        'BIOS'    { '-updateType=bios' }
    }

    Write-Information "Scanning with $dcuExe..." -InformationAction Continue
    & $dcuExe /scan -report="$env:TEMP\dcu-scan"
    Write-Information "Applying updates..." -InformationAction Continue
    $exit = & $dcuExe /applyUpdates $typeArg -reboot=disable
    $exitCode = $LASTEXITCODE

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Category     = $cat
        ExitCode     = $exitCode
        Success      = ($exitCode -eq 0)
    }
} -ErrorAction Stop
