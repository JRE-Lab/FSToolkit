<#
.SYNOPSIS Enumerate USB devices on the target and flag mass-storage (removable drives) for security review.
.NOTES Mass-storage devices are highlighted because unauthorized USB drives are a common data-exfil / malware vector.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Map USB mass-storage instances so we can flag removable drives.
    $storageIds = @(Get-PnpDevice -Class 'DiskDrive' -ErrorAction SilentlyContinue |
        Where-Object { $_.InstanceId -like 'USBSTOR*' -or $_.InstanceId -like '*USB*' } |
        Select-Object -ExpandProperty FriendlyName)

    Get-PnpDevice -Class 'USB' -ErrorAction SilentlyContinue | ForEach-Object {
        $isStorage = $_.FriendlyName -match 'Mass Storage|Disk|Flash|UFD|Storage'
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Name         = $_.FriendlyName
            Status       = $_.Status
            Class        = $_.Class
            MassStorage  = [bool]$isStorage
            Present      = ($_.Status -eq 'OK')
            InstanceId   = $_.InstanceId
        }
    } | Sort-Object MassStorage -Descending
} -ErrorAction Stop
