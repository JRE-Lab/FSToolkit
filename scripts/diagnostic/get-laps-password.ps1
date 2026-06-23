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

# Try new Windows LAPS first, fall back to legacy Microsoft LAPS
$result = $null
try {
    Import-Module LAPS -ErrorAction Stop
    Write-Verbose 'Using Windows LAPS (native)'
    $laps = Get-LapsADPassword -Identity $ComputerName -AsPlainText -ErrorAction Stop
    $result = [pscustomobject]@{
        ComputerName = $ComputerName
        Account      = $laps.Account
        Password     = $laps.Password
        PasswordUpdateTime = $laps.PasswordUpdateTime
        ExpirationTimestamp = $laps.ExpirationTimestamp
        Source       = 'Windows LAPS'
    }
}
catch {
    Write-Verbose "Windows LAPS not available ($($_.Exception.Message)), trying legacy AdmPwd..."
    Import-Module AdmPwd.PS -ErrorAction Stop
    $legacy = Get-AdmPwdPassword -ComputerName $ComputerName -ErrorAction Stop
    $result = [pscustomobject]@{
        ComputerName = $ComputerName
        Account      = 'Administrator'
        Password     = $legacy.Password
        PasswordUpdateTime  = $null
        ExpirationTimestamp = $legacy.ExpirationTimestamp
        Source       = 'Legacy LAPS (AdmPwd)'
    }
}

Write-Warning 'LAPS password revealed. This access has been audit-logged.'
$result
