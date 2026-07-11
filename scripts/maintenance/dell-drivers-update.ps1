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

    # dcu-cli exit codes that are NOT failures:
    #   0   = updates applied, no reboot needed
    #   1   = updates applied, reboot required (the normal outcome with -reboot=disable)
    #   5   = reboot required from a prior operation before more updates can apply
    #   500 = no applicable updates found (system already up to date)
    # Anything else (2/3/4/501/502/1000/...) is a real dcu-cli failure.
    $successCodes = @(0, 1, 5, 500)

    [pscustomobject]@{
        ComputerName   = $env:COMPUTERNAME
        Category       = $cat
        ExitCode       = $exitCode
        RebootRequired = ($exitCode -eq 1 -or $exitCode -eq 5)
        Success        = ($successCodes -contains $exitCode)
    }
} -ErrorAction Stop
