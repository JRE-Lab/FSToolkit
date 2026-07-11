<#
.SYNOPSIS Copy a backed-up profile back into C:\Users\<n> on the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$BackupPath
)
$ErrorActionPreference = 'Stop'

if (-not $UserName) { throw 'UserName parameter required — which profile to restore?' }
if (-not (Test-Path $BackupPath)) { throw "Backup source $BackupPath not accessible." }

# For a local/loopback target the orchestrator passes "." — "\\.\C$" is the Win32 device namespace,
# not an admin share, so it never resolves. Use the plain local path in that case.
$isLocalTarget = $ComputerName -eq '.' -or $ComputerName -ieq 'localhost' -or $ComputerName -eq '127.0.0.1' -or
                 ($ComputerName.Split('.')[0]) -ieq $env:COMPUTERNAME
$destination = if ($isLocalTarget) { "C:\Users\$UserName" } else { "\\$ComputerName\C$\Users\$UserName" }
if (-not (Test-Path $destination)) { New-Item -ItemType Directory -Path $destination -Force | Out-Null }

Write-Information "Restoring $BackupPath -> $destination" -InformationAction Continue

$args = @($BackupPath, $destination, '/E', '/R:1', '/W:2', '/NFL', '/NDL', '/NP', '/MT:8')
& robocopy.exe @args | Out-Null

[pscustomobject]@{
    ComputerName = $ComputerName
    User         = $UserName
    Source       = $BackupPath
    Destination  = $destination
    ExitCode     = $LASTEXITCODE
    Success      = ($LASTEXITCODE -lt 8)
}
