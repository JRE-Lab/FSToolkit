<#
.SYNOPSIS Clear cached creds preventing O365 sign-out.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    # Remove O365 Identity cache
    $idCache = "$env:LOCALAPPDATA\Microsoft\IdentityCache"
    if (Test-Path $idCache) { Remove-Item $idCache -Recurse -Force -ErrorAction SilentlyContinue }

    # Clear stored creds via cmdkey
    & cmdkey.exe /list | Select-String -Pattern 'Target:\s+(MicrosoftAccount|MicrosoftOffice16|LegacyGeneric)' |
        ForEach-Object {
            $tgt = ($_ -split 'Target:\s+')[1].Trim()
            if ($tgt) { & cmdkey.exe /delete:$tgt | Out-Null }
        }

    # Reset WAM (Web Account Manager) entries for Microsoft identity
    $wamPath = "$env:LOCALAPPDATA\Packages\Microsoft.AAD.BrokerPlugin_cw5n1h2txyewy\AC\TokenBroker"
    if (Test-Path $wamPath) { Remove-Item "$wamPath\*" -Recurse -Force -ErrorAction SilentlyContinue }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; IdentityCacheCleared = $true }
} -ErrorAction Stop
