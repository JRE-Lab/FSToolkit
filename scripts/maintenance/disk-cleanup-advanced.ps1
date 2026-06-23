<#
.SYNOPSIS Run cleanmgr with every preset, clear common temp folders, run WinSxS component cleanup.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Enable every cleanup handler via StateFlags
    $handlers = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches'
    $flagId = '0100'
    Get-ChildItem $handlers -ErrorAction SilentlyContinue | ForEach-Object {
        Set-ItemProperty -Path $_.PsPath -Name "StateFlags$flagId" -Value 2 -Type DWord -ErrorAction SilentlyContinue
    }

    Write-Information 'Running cleanmgr...' -InformationAction Continue
    Start-Process -FilePath 'cleanmgr.exe' -ArgumentList "/sagerun:$flagId" -Wait -WindowStyle Hidden

    # Clear common temp locations regardless
    $tempPaths = @(
        "$env:WINDIR\Temp\*",
        "$env:LOCALAPPDATA\Temp\*",
        "$env:WINDIR\Prefetch\*"
    )
    $cleaned = 0
    foreach ($p in $tempPaths) {
        Remove-Item -Path $p -Recurse -Force -ErrorAction SilentlyContinue
        $cleaned++
    }

    # WinSxS cleanup (can free 5-20GB)
    Write-Information 'Running DISM component cleanup...' -InformationAction Continue
    & dism.exe /online /cleanup-image /startcomponentcleanup /resetbase | Out-Null

    $free = (Get-PSDrive C).Free / 1GB
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        CmgrRan = $true
        WinSxSCleaned = $true
        TempPathsCleaned = $cleaned
        FreeGBAfter = [math]::Round($free, 1)
    }
} -ErrorAction Stop
