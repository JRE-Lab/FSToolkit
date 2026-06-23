<#
.SYNOPSIS Suspend BitLocker protectors then resume — standard "BitLocker won't unlock" fix.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $vol = Get-BitLockerVolume -MountPoint 'C:' -ErrorAction Stop
    if ($vol.ProtectionStatus -eq 'Off') {
        Write-Warning 'BitLocker is not protecting C: — nothing to toggle.'
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Toggled = $false; Reason = 'Not protected' }
    }
    Write-Information 'Suspending BitLocker on C: ...' -InformationAction Continue
    Suspend-BitLocker -MountPoint 'C:' -RebootCount 0 | Out-Null
    Start-Sleep -Seconds 2
    Write-Information 'Resuming BitLocker on C: ...' -InformationAction Continue
    Resume-BitLocker -MountPoint 'C:' | Out-Null
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Toggled      = $true
        NewStatus    = (Get-BitLockerVolume -MountPoint 'C:').ProtectionStatus.ToString()
    }
} -ErrorAction Stop
