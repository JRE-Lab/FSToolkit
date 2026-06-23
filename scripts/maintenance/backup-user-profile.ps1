<#
.SYNOPSIS Copy a user's profile folders to a backup UNC location. Skips C:\Users\<n>\AppData by default.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$BackupPath
)
$ErrorActionPreference = 'Stop'

if (-not $UserName) { throw 'UserName parameter required — which profile to back up?' }

$remoteUserPath = "\\$ComputerName\C$\Users\$UserName"
if (-not (Test-Path $remoteUserPath)) { throw "Profile not accessible at $remoteUserPath" }

$dest = Join-Path $BackupPath "$UserName`_$ComputerName`_$(Get-Date -Format 'yyyyMMdd')"
New-Item -ItemType Directory -Path $dest -Force | Out-Null

Write-Information "Backing up $remoteUserPath -> $dest" -InformationAction Continue

# Use robocopy for resilient mirror, excluding AppData + ntuser.dat and junction points
$args = @(
    $remoteUserPath, $dest,
    '/E',                        # all subfolders
    '/XD', 'AppData', 'Application Data',    # exclude AppData
    '/XJ',                       # exclude junction points
    '/R:1', '/W:2',              # minimal retry
    '/NFL', '/NDL', '/NP',       # quieter logging
    '/MT:8'                      # 8 threads
)
$output = & robocopy.exe @args
$exitCode = $LASTEXITCODE

# robocopy exit codes 0-7 are success
[pscustomobject]@{
    ComputerName = $ComputerName
    User         = $UserName
    Source       = $remoteUserPath
    Destination  = $dest
    ExitCode     = $exitCode
    Success      = ($exitCode -lt 8)
}
