<#
.SYNOPSIS Restart a Windows service on the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$ServiceName
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $ServiceName -ScriptBlock {
    param($name)
    $svc = Get-Service -Name $name -ErrorAction SilentlyContinue
    if (-not $svc) { throw "Service '$name' not found." }

    Write-Information "Restarting $name (current: $($svc.Status))" -InformationAction Continue
    Restart-Service -Name $name -Force -ErrorAction Stop
    $svc.Refresh()
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Service = $name
        NewStatus = (Get-Service -Name $name).Status.ToString()
    }
} -ErrorAction Stop
