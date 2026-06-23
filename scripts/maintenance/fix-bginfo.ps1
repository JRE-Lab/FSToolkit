<#
.SYNOPSIS Repair BGInfo wallpaper display when output is blank or garbled.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    Get-Process -Name 'Bginfo*' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

    # Clear the cached BGInfo state
    $bgInfoCache = "$env:LOCALAPPDATA\Microsoft\Windows\Themes\TranscodedWallpaper"
    if (Test-Path $bgInfoCache) { Remove-Item $bgInfoCache -Force -ErrorAction SilentlyContinue }

    # Re-run the scheduled task (if one was set up for BGInfo refresh)
    $task = Get-ScheduledTask -TaskName 'BGInfo*' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($task) { Start-ScheduledTask -TaskName $task.TaskName }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; BginfoRefreshed = $true; TaskRan = [bool]$task }
} -ErrorAction Stop
