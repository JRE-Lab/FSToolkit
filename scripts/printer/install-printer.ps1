<#
.SYNOPSIS Install a network (\\server\queue) or local (name+driver+port) printer on the target.
.DESCRIPTION
  Network printers are added as a per-user connection (Add-Printer -ConnectionName). Over WinRM the
  connection is created under the account FSToolkit connected as (the technician/admin), not
  necessarily the interactively logged-on end user, and Add-Printer -ConnectionName has no option to
  target another user's hive. The identity the connection was actually created for is returned in
  InstalledFor so the scope is explicit instead of an assumed success, and Installed is derived from
  a real post-check rather than hardcoded.
  Local printers require a real driver-store driver name (DriverName, distinct from the queue name)
  and a real port. Hardware ports (USB/DOT4/LPT/COM/WSD) are created by Windows PnP when the device
  is attached and are never fabricated here (a placeholder Local Monitor port would print to nowhere).
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$PrinterPath,
    [string]$DriverName,
    [string]$PortName = 'USB001'
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $PrinterPath, $DriverName, $PortName -ScriptBlock {
    param($path, $driver, $port)
    $ErrorActionPreference = 'Stop'

    if ($path -like '\\*') {
        # Network printer connection (\\server\queue).
        # Add-Printer -ConnectionName is inherently per-user and cannot be redirected to another
        # user's hive; over WinRM it lands in the connecting (admin) account's profile on the target.
        # Report the identity it was actually created for, and derive Installed from a real check.
        Write-Information "Adding network printer $path" -InformationAction Continue
        $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
        Add-Printer -ConnectionName $path -ErrorAction Stop
        $installed = [bool](Get-Printer -Name $path -ErrorAction SilentlyContinue)
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Type         = 'Network'
            Path         = $path
            InstalledFor = $identity
            Installed    = $installed
        }
    }
    else {
        # Local printer.
        Write-Information "Adding local printer '$path' on port $port" -InformationAction Continue

        if ([string]::IsNullOrWhiteSpace($driver)) {
            throw "DriverName is required for a local printer and must exactly match a driver already in the target's driver store (e.g. 'HP LaserJet MFP M428f-M429f PCL-6'). The printer name '$path' is not a driver name."
        }
        if (-not (Get-PrinterDriver -Name $driver -ErrorAction SilentlyContinue)) {
            throw "Printer driver '$driver' is not present in the target's driver store. Install the driver first (or correct the name), then retry."
        }

        if (-not (Get-PrinterPort -Name $port -ErrorAction SilentlyContinue)) {
            if ($port -match '^(USB|DOT4|LPT|COM|WSD)') {
                throw "Hardware port '$port' does not exist on the target. USB/DOT4/LPT/COM/WSD ports are created automatically by Windows when the device is connected; attach the printer (or specify an existing port) instead of creating a placeholder Local Monitor port that would print to nowhere."
            }
            # Non-hardware port name (e.g. a named local port): create it, and fail loudly if it can't be made.
            Add-PrinterPort -Name $port -ErrorAction Stop
        }

        Add-Printer -Name $path -DriverName $driver -PortName $port -ErrorAction Stop
        $installed = [bool](Get-Printer -Name $path -ErrorAction SilentlyContinue)
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Type         = 'Local'
            Path         = $path
            Port         = $port
            DriverName   = $driver
            Installed    = $installed
        }
    }
} -ErrorAction Stop
