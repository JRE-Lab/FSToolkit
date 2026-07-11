<#
.SYNOPSIS Install the SNMP Windows optional feature.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Win10/11 uses SNMP as an optional feature capability
    $caps = Get-WindowsCapability -Online | Where-Object { $_.Name -like 'SNMP*' }
    $installed = @()
    $failed = @()
    foreach ($c in $caps) {
        if ($c.State -ne 'Installed') {
            Write-Information "Installing $($c.Name)..." -InformationAction Continue
            Add-WindowsCapability -Online -Name $c.Name -ErrorAction SilentlyContinue | Out-Null
            # Do not trust the mere attempt: DISM failures (e.g. 0x800f0954 when the
            # Features-on-Demand source is blocked) are non-terminating and swallowed by
            # SilentlyContinue. Re-query the capability and count it installed only if the
            # post-install state actually reached 'Installed'.
            $state = (Get-WindowsCapability -Online -Name $c.Name -ErrorAction SilentlyContinue).State
            if ($state -eq 'Installed') {
                $installed += $c.Name
            } else {
                $failed += $c.Name
            }
        }
    }
    # Surface a real failure instead of a false success. FeaturesInstalled/Names now reflect
    # only capabilities that verifiably installed.
    if ($failed.Count -gt 0) {
        throw "Failed to install SNMP capability: $($failed -join ', '). Installed: $(if ($installed.Count) { $installed -join ', ' } else { 'none' })."
    }
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; FeaturesInstalled = $installed.Count; Names = $installed -join ', ' }
} -ErrorAction Stop
