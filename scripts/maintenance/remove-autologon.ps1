<#
.SYNOPSIS Clear Winlogon autologon registry values.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $k = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
    $failed = @()
    foreach ($v in 'AutoAdminLogon','DefaultUserName','DefaultPassword','DefaultDomainName','ForceAutoLogon','AutoLogonCount') {
        # Only act on values that are actually present.
        $exists = $null -ne (Get-ItemProperty -Path $k -Name $v -ErrorAction SilentlyContinue)
        if (-not $exists) { continue }
        Remove-ItemProperty -Path $k -Name $v -ErrorAction SilentlyContinue
        # Re-read to confirm the delete actually took effect (ACL-hardened keys /
        # insufficient registry-delete rights leave the value in place).
        if ($null -ne (Get-ItemProperty -Path $k -Name $v -ErrorAction SilentlyContinue)) {
            $failed += $v
        }
    }
    # Derive the reported outcome from the post-check, never a hardcoded $true.
    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; AutoLogonRemoved = ($failed.Count -eq 0) }
} -ErrorAction Stop
