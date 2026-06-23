<#
.SYNOPSIS
  Collect hardware / OS / BitLocker info for a remote workstation.
.NOTES
  Uses CIM session over WSMan. Target must have PSRemoting enabled (Enable-PSRemoting).
  For domain-joined workstations in an AD environment this is typically GPO-deployed.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

$session = $null
try {
    Write-Information "Opening CIM session to $ComputerName..."
    $session = New-CimSession -ComputerName $ComputerName -ErrorAction Stop

    $cs  = Get-CimInstance -CimSession $session -ClassName Win32_ComputerSystem
    $os  = Get-CimInstance -CimSession $session -ClassName Win32_OperatingSystem
    $bios = Get-CimInstance -CimSession $session -ClassName Win32_BIOS
    $cpu = Get-CimInstance -CimSession $session -ClassName Win32_Processor | Select-Object -First 1

    # BitLocker status — separate remote invocation, BL cmdlets aren't CIM-accessible
    $bl = try {
        Invoke-Command -ComputerName $ComputerName -ScriptBlock {
            Get-BitLockerVolume -MountPoint 'C:' -ErrorAction Stop |
                Select-Object -ExpandProperty VolumeStatus
        } -ErrorAction Stop
    } catch { 'Unknown' }

    $uptime = (Get-Date) - $os.LastBootUpTime

    [pscustomobject]@{
        ComputerName = $ComputerName
        Manufacturer = $cs.Manufacturer
        Model        = $cs.Model
        Serial       = $bios.SerialNumber
        BiosVersion  = $bios.SMBIOSBIOSVersion
        Cpu          = $cpu.Name
        OsVersion    = $os.Caption
        OsBuild      = $os.BuildNumber
        RamGB        = [math]::Round($cs.TotalPhysicalMemory / 1GB, 1)
        LastBoot     = $os.LastBootUpTime
        UptimeDays   = [math]::Round($uptime.TotalDays, 1)
        BitLocker    = $bl
    }
}
finally {
    if ($session) { Remove-CimSession -CimSession $session -ErrorAction SilentlyContinue }
}
