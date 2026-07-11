<#
.SYNOPSIS
  Copy a file from the admin's workstation to \\<target>\c$\<destPath>. Uses SMB, not WinRM.
.DESCRIPTION
  Useful for pre-staging installers, drivers, or scripts before running them, and for copies to
  boxes that don't have PSRemoting enabled yet. Verifies the destination was written by hashing.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [Parameter(Mandatory)] [string] $SourcePath,
    [Parameter(Mandatory)] [string] $DestinationPath,
    [switch] $Overwrite
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $SourcePath)) {
    throw "Source not found on admin workstation: $SourcePath"
}
$src = Get-Item -LiteralPath $SourcePath
if (-not $src.PSIsContainer -eq $false) {
    throw "Source must be a file, not a directory: $SourcePath"
}

$rel = $DestinationPath.TrimStart('\','/')
if ($rel -match '^[A-Za-z]:') { $rel = $rel.Substring(2).TrimStart('\','/') }

# Loopback safety: the framework passes '.' (and other local aliases) for the local machine.
# '\\.\c$\...' is the Win32 device namespace, NOT an SMB UNC, so Test-Path/New-Item throw on it.
# For a local target, write straight to the local C:\ path (the c$ admin share always maps to C:)
# instead of round-tripping through SMB to ourselves.
$isLocal = [string]::IsNullOrWhiteSpace($ComputerName) -or
           $ComputerName -eq '.' -or
           $ComputerName -eq 'localhost' -or
           $ComputerName -eq '127.0.0.1' -or
           $ComputerName -eq $env:COMPUTERNAME
if ($isLocal) {
    $unc = "C:\$rel"
} else {
    $unc = "\\$ComputerName\c`$\$rel"
}

$destDir = Split-Path -Path $unc -Parent
if (-not (Test-Path -LiteralPath $destDir)) {
    New-Item -ItemType Directory -Path $destDir -Force | Out-Null
}

if ((Test-Path -LiteralPath $unc) -and -not $Overwrite) {
    throw "Destination exists and -Overwrite not set: $unc"
}

Copy-Item -LiteralPath $src.FullName -Destination $unc -Force

$srcHash = (Get-FileHash -LiteralPath $src.FullName -Algorithm SHA256).Hash
$dstHash = (Get-FileHash -LiteralPath $unc -Algorithm SHA256).Hash

[pscustomobject]@{
    ComputerName   = $ComputerName
    Source         = $src.FullName
    Destination    = $unc
    SizeBytes      = $src.Length
    SourceHash     = $srcHash
    DestinationHash = $dstHash
    Verified       = ($srcHash -eq $dstHash)
}
