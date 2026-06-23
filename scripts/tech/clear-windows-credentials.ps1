<#
.SYNOPSIS
  Clear cached Windows credentials for all users on a remote workstation.
.NOTES
  Fixes account lockouts and stale cred issues. Runs cmdkey /list → filters → /delete each.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $listing = & cmdkey.exe /list 2>&1
    $targets = $listing | Select-String -Pattern 'Target:\s+(.+)' |
               ForEach-Object { $_.Matches[0].Groups[1].Value.Trim() }

    if (-not $targets) {
        Write-Information 'No cached credentials to clear.' -InformationAction Continue
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Cleared = 0 }
    }

    $count = 0
    foreach ($t in $targets) {
        Write-Information "Deleting: $t" -InformationAction Continue
        & cmdkey.exe /delete:$t | Out-Null
        if ($LASTEXITCODE -eq 0) { $count++ }
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        Cleared      = $count
        Attempted    = $targets.Count
    }
} -ErrorAction Stop
