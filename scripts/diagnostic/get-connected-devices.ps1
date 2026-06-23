<#
.SYNOPSIS
    Enumerate every attached peripheral on the target with driver information.
.DESCRIPTION
    Pulls from two sources:
      1. Get-PnpDevice — device presence, status, class, instance ID
      2. Win32_PnPSignedDriver (CIM) — driver provider, version, date, signed state
    Joins them by InstanceId and emits one row per device. Filtered by class
    (printers / scanners / fax / storage / audio / video / USB / network by default).

    For printers specifically, also enriches with print-queue-level detail
    (share name, port, default flag) via Get-Printer / Get-PrinterDriver.
.NOTES
    Default class filter matches the v9.4 workflow ("see everything plugged in").
    Pass -Classes '*' for the full kernel device list (verbose — hundreds of rows).
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [string]$Classes = '',
    [bool]$IncludeDisabled = $false
)
$ErrorActionPreference = 'Stop'

# Translate the comma-separated class list into a concrete filter set.
# Default set covers the peripheral categories operators care about (not every kernel driver).
$classFilter = if ([string]::IsNullOrWhiteSpace($Classes)) {
    @('Printer','PrintQueue','Image','Scanner','Fax',
      'USB','USBDevice','HIDClass',
      'DiskDrive','CDROM','FloppyDisk','TapeDrive','SCSIAdapter',
      'Media','MEDIA','AudioEndpoint','Sound',
      'Display','Monitor','Camera',
      'Net','NetAdapter','Modem',
      'Biometric','SmartCardReader',
      'Keyboard','Mouse')
}
elseif ($Classes -eq '*') { $null }   # null = no filter, return everything
else { $Classes -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ } }

Invoke-Command -ComputerName $ComputerName -ArgumentList (,$classFilter), $IncludeDisabled -ScriptBlock {
    param($classes, $includeDisabled)

    # --- 1. All PnP devices ----------------------------------------------
    $pnp = if ($classes) {
        Get-PnpDevice -Class $classes -ErrorAction SilentlyContinue
    } else {
        Get-PnpDevice -ErrorAction SilentlyContinue
    }

    if (-not $includeDisabled) {
        $pnp = $pnp | Where-Object { $_.Status -ne 'Unknown' -and $_.Status -ne 'Error' }
    }

    # --- 2. Signed driver metadata — hash by DeviceID for O(1) join ------
    $drivers = @{}
    Get-CimInstance -ClassName Win32_PnPSignedDriver -ErrorAction SilentlyContinue | ForEach-Object {
        if ($_.DeviceID) { $drivers[$_.DeviceID] = $_ }
    }

    # --- 3. Printer-specific enrichment — joined by PNPDeviceID ----------
    $printerByPnp = @{}
    Get-Printer -ErrorAction SilentlyContinue | ForEach-Object {
        $printer = $_
        # Get-Printer doesn't expose PnP ID directly; join via driver name to the PnpDevice list
        if ($printer.Name) {
            $printerByPnp[$printer.Name] = $printer
        }
    }

    # --- 4. Emit joined rows ---------------------------------------------
    foreach ($d in $pnp) {
        $drv = $drivers[$d.InstanceId]
        $isPrinter = ($d.Class -eq 'Printer' -or $d.Class -eq 'PrintQueue')

        $printerExtra = $null
        if ($isPrinter) {
            $match = $printerByPnp.Values | Where-Object {
                $_.Name -eq $d.FriendlyName -or $d.FriendlyName -like "*$($_.Name)*"
            } | Select-Object -First 1
            if ($match) {
                $printerExtra = [pscustomobject]@{
                    Port        = $match.PortName
                    Shared      = $match.Shared
                    IsDefault   = [bool]((Get-CimInstance Win32_Printer -Filter "Name = '$($match.Name.Replace("'","''"))'" -ErrorAction SilentlyContinue).Default)
                }
            }
        }

        [pscustomobject]@{
            ComputerName    = $env:COMPUTERNAME
            Category        = switch -Wildcard ($d.Class) {
                'Printer*'      { 'Printer' }
                'PrintQueue'    { 'Printer' }
                'Image'         { 'Scanner / Imaging' }
                'Scanner'       { 'Scanner / Imaging' }
                'Fax'           { 'Fax' }
                'Camera'        { 'Camera' }
                'USB*'          { 'USB' }
                'HIDClass'      { 'USB HID' }
                'DiskDrive'     { 'Storage' }
                'CDROM'         { 'Storage (optical)' }
                'SCSIAdapter'   { 'Storage controller' }
                'AudioEndpoint' { 'Audio' }
                'Media'         { 'Audio' }
                'MEDIA'         { 'Audio' }
                'Sound'         { 'Audio' }
                'Display'       { 'Display adapter' }
                'Monitor'       { 'Monitor' }
                'Net*'          { 'Network' }
                'Modem'         { 'Network' }
                'Biometric'     { 'Biometric' }
                'SmartCardReader' { 'Smart card reader' }
                'Keyboard'      { 'Input (keyboard)' }
                'Mouse'         { 'Input (mouse)' }
                default         { $d.Class }
            }
            DeviceName      = $d.FriendlyName
            Status          = $d.Status
            Manufacturer    = $d.Manufacturer
            Class           = $d.Class
            InstanceId      = $d.InstanceId

            # Driver metadata — null if Win32_PnPSignedDriver had no row for this device
            DriverProvider  = $drv.DriverProviderName
            DriverVersion   = $drv.DriverVersion
            DriverDate      = if ($drv -and $drv.DriverDate) {
                                  try { ([DateTime]$drv.DriverDate).ToString('yyyy-MM-dd') } catch { $null }
                              } else { $null }
            IsSigned        = $drv.IsSigned
            InfName         = $drv.InfName

            # Printer-specific fields (null for non-printers)
            PrinterPort     = $printerExtra.Port
            PrinterShared   = $printerExtra.Shared
            PrinterIsDefault= $printerExtra.IsDefault
        }
    }
} -ErrorAction Stop | Sort-Object Category, DeviceName
