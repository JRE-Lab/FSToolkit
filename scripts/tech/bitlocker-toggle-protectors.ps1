<#
.SYNOPSIS Suspend BitLocker protectors then resume — standard "BitLocker won't unlock" fix.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # The remote runspace defaults to $ErrorActionPreference='Continue'; the client-side
    # value on line 5 does NOT propagate here. Set it so a failed protector operation
    # becomes terminating (and thus a real action failure) instead of being swallowed.
    $ErrorActionPreference = 'Stop'
    $vol = Get-BitLockerVolume -MountPoint 'C:' -ErrorAction Stop
    if ($vol.ProtectionStatus -eq 'Off') {
        Write-Warning 'BitLocker is not protecting C: — nothing to toggle.'
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Toggled = $false; Reason = 'Not protected' }
    }
    Write-Information 'Suspending BitLocker on C: ...' -InformationAction Continue
    Suspend-BitLocker -MountPoint 'C:' -RebootCount 0 -ErrorAction Stop | Out-Null
    Start-Sleep -Seconds 2
    Write-Information 'Resuming BitLocker on C: ...' -InformationAction Continue
    Resume-BitLocker -MountPoint 'C:' -ErrorAction Stop | Out-Null
    # Derive the result from an actual post-check, never a hardcoded $true: if protection
    # did not come back On, the volume is left suspended (protection OFF) — fail loudly so
    # the technician is told to re-enable it rather than seeing a false success.
    $newStatus = (Get-BitLockerVolume -MountPoint 'C:' -ErrorAction Stop).ProtectionStatus.ToString()
    if ($newStatus -ne 'On') {
        throw "BitLocker protection on C: is still '$newStatus' after resume — the volume was left suspended (protection OFF). Run 'Resume-BitLocker -MountPoint C:' on $env:COMPUTERNAME to restore protection."
    }
    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Toggled      = $true
        NewStatus    = $newStatus
    }
} -ErrorAction Stop
