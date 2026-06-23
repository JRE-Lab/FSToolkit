<#
.SYNOPSIS
  Copy a file FROM \\<target>\c$\<sourcePath> down to the admin workstation. Uses SMB, not WinRM.
.DESCRIPTION
  Inverse of push-file-cshare. Useful for grabbing crash dumps, logs, ProcMon traces, etc.
  off a user's machine for analysis.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [Parameter(Mandatory)] [string] $SourcePath,
    [Parameter(Mandatory)] [string] $DestinationPath,
    [switch] $Overwrite
)

$ErrorActionPreference = 'Stop'

$rel = $SourcePath.TrimStart('\','/')
if ($rel -match '^[A-Za-z]:') { $rel = $rel.Substring(2).TrimStart('\','/') }
$unc = "\\$ComputerName\c`$\$rel"

if (-not (Test-Path -LiteralPath $unc)) {
    throw "Source not found on target: $unc"
}
$src = Get-Item -LiteralPath $unc

$destDir = Split-Path -Path $DestinationPath -Parent
if ($destDir -and -not (Test-Path -LiteralPath $destDir)) {
    New-Item -ItemType Directory -Path $destDir -Force | Out-Null
}

if ((Test-Path -LiteralPath $DestinationPath) -and -not $Overwrite) {
    throw "Destination exists and -Overwrite not set: $DestinationPath"
}

Copy-Item -LiteralPath $unc -Destination $DestinationPath -Force

$srcHash = (Get-FileHash -LiteralPath $unc -Algorithm SHA256).Hash
$dstHash = (Get-FileHash -LiteralPath $DestinationPath -Algorithm SHA256).Hash

[pscustomobject]@{
    ComputerName   = $ComputerName
    Source         = $unc
    Destination    = $DestinationPath
    SizeBytes      = $src.Length
    SourceHash     = $srcHash
    DestinationHash = $dstHash
    Verified       = ($srcHash -eq $dstHash)
}
