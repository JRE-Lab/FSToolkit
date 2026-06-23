<#
.SYNOPSIS Install the SNMP Windows optional feature.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Win10/11 uses SNMP as an optional feature capability
    $caps = Get-WindowsCapability -Online | Where-Object { $_.Name -like 'SNMP*' }
    $installed = @()
    foreach ($c in $caps) {
        if ($c.State -ne 'Installed') {
            Write-Information "Installing $($c.Name)..." -InformationAction Continue
            Add-WindowsCapability -Online -Name $c.Name -ErrorAction SilentlyContinue | Out-Null
            $installed += $c.Name
        }
    }
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; FeaturesInstalled = $installed.Count; Names = $installed -join ', ' }
} -ErrorAction Stop
