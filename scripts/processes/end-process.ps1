<#
.SYNOPSIS Stop one or more processes by name on the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$ProcessNames
)
$ErrorActionPreference = 'Stop'

$names = $ProcessNames -split ',' | ForEach-Object { $_.Trim() -replace '(?i)\.exe$', '' } | Where-Object { $_ }

# Pass names + user as a single hashtable so Invoke-Command -ArgumentList does not flatten the array
# (a bare array argument gets spread across the scriptblock's positional params).
$payload = @{ Names = @($names); User = $UserName }

Invoke-Command -ComputerName $ComputerName -ArgumentList $payload -ScriptBlock {
    param($payload)
    $list       = @($payload.Names)
    $targetUser = $payload.User

    # When a target user is supplied, constrain the kill to that user's OWN processes so on a
    # multi-user/RDS/Citrix host we don't terminate every logged-on user's instance of the process.
    # Use CIM GetOwner (works without elevation) rather than Get-Process -IncludeUserName, which
    # REQUIRES elevation and throws a terminating error on a non-admin local session.
    $wantUser = $null
    if (-not [string]::IsNullOrWhiteSpace($targetUser)) { $wantUser = ($targetUser -replace '.*\\', '').Trim() }

    $killed = @()
    foreach ($n in $list) {
        $targets = @()
        if ($wantUser) {
            Get-CimInstance Win32_Process -Filter "Name='$n.exe'" -ErrorAction SilentlyContinue | ForEach-Object {
                $owner = Invoke-CimMethod -InputObject $_ -MethodName GetOwner -ErrorAction SilentlyContinue
                if ($owner -and $owner.User -and ($owner.User -ieq $wantUser)) {
                    $targets += [pscustomobject]@{ Name = ($_.Name -replace '(?i)\.exe$', ''); Id = [int]$_.ProcessId }
                }
            }
        } else {
            $targets = Get-Process -Name $n -ErrorAction SilentlyContinue |
                ForEach-Object { [pscustomobject]@{ Name = $_.Name; Id = $_.Id } }
        }
        foreach ($p in $targets) {
            try {
                Stop-Process -Id $p.Id -Force -ErrorAction Stop
                $killed += [pscustomobject]@{ Name = $p.Name; Pid = $p.Id; Stopped = $true }
            } catch {
                $killed += [pscustomobject]@{ Name = $p.Name; Pid = $p.Id; Stopped = $false; Error = $_.Exception.Message }
            }
        }
    }
    if ($killed.Count -eq 0) { Write-Warning 'No matching processes found.' }
    $killed
} -ErrorAction Stop
