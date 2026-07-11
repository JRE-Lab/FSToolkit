<#
.SYNOPSIS
  Retrieve the current LAPS password for a workstation from Active Directory.
.NOTES
  Requires the LAPS module (Windows LAPS, built into Win11/Server 2022+) or the legacy AdmPwd module.
  Caller must have 'Read LAPS password' delegated on the computer object's OU.
  This action is flagged IsSensitive → hash-chain audit entry gets a sensitive=1 flag.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

# Loopback normalization: the framework collapses every local-machine alias to '.', which
# is not a resolvable AD computer identity. LAPS is queried from AD by the machine's real
# name, so map any local alias to the actual computer name before querying.
$identity = $ComputerName
if ([string]::IsNullOrWhiteSpace($ComputerName) -or
    $ComputerName -eq '.' -or
    $ComputerName -eq 'localhost' -or
    $ComputerName -eq '127.0.0.1' -or
    $ComputerName -eq $env:COMPUTERNAME) {
    $identity = $env:COMPUTERNAME
}

# Prefer new Windows LAPS; only fall back to legacy Microsoft LAPS when the Windows LAPS
# MODULE itself is absent. A query failure once the module is loaded (missing delegation,
# no stored password, mistyped name) is a real error and must surface as-is, not be masked
# by an unconditional 'AdmPwd.PS module not found' from the legacy fallback.
$result = $null
$windowsLapsAvailable = $false
try {
    Import-Module LAPS -ErrorAction Stop
    $windowsLapsAvailable = $true
    Write-Verbose 'Using Windows LAPS (native)'
}
catch {
    Write-Verbose "Windows LAPS module not available ($($_.Exception.Message)), falling back to legacy AdmPwd..."
}

if ($windowsLapsAvailable) {
    $laps = Get-LapsADPassword -Identity $identity -AsPlainText -ErrorAction Stop
    $result = [pscustomobject]@{
        ComputerName = $identity
        Account      = $laps.Account
        Password     = $laps.Password
        PasswordUpdateTime = $laps.PasswordUpdateTime
        ExpirationTimestamp = $laps.ExpirationTimestamp
        Source       = 'Windows LAPS'
    }
}
else {
    Import-Module AdmPwd.PS -ErrorAction Stop
    $legacy = Get-AdmPwdPassword -ComputerName $identity -ErrorAction Stop
    $result = [pscustomobject]@{
        ComputerName = $identity
        Account      = 'Administrator'
        Password     = $legacy.Password
        PasswordUpdateTime  = $null
        ExpirationTimestamp = $legacy.ExpirationTimestamp
        Source       = 'Legacy LAPS (AdmPwd)'
    }
}

Write-Warning 'LAPS password revealed. This access has been audit-logged.'
$result
