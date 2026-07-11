<#
.SYNOPSIS
  Report the top folders by recursive size under a given path. Answers "what's eating C:\?".
.NOTES
  Single filesystem walk; aggregates size into every ancestor folder up to $Depth.
  Tolerant of ACL denials (-ErrorAction SilentlyContinue) — emits a warning row with the skip count.
  Emits PS 5.1-compatible code because the target workstation's PS version is not guaranteed to be 7.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [string] $Path = 'C:\',
    [int] $Depth = 2,
    [int] $TopN = 25
)

$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $Path, $Depth, $TopN -ScriptBlock {
    param($Path, $Depth, $TopN)

    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Path not found on target: $Path"
    }

    Write-Information "Scanning $Path (depth=$Depth) — large volumes can take several minutes..." -InformationAction Continue

    $rootTrim = $Path.TrimEnd('\')
    $rootLen = $rootTrim.Length
    $sizes   = @{}
    $counts  = @{}
    $errs    = @()

    Get-ChildItem -LiteralPath $Path -Recurse -File -Force -ErrorAction SilentlyContinue -ErrorVariable +errs | ForEach-Object {
        $rel = $_.FullName.Substring($rootLen).TrimStart('\')
        $parts = $rel.Split('\')
        $maxAncestorDepth = [math]::Min($Depth, $parts.Count - 1)
        # $d = 0 is the scan root itself. Starting the loop at 0 attributes files that
        # sit directly in the root (e.g. C:\pagefile.sys, C:\hiberfil.sys, C:\swapfile.sys),
        # which have no subfolder ancestor, to the root bucket instead of dropping them.
        # This also yields a correct root/grand-total row that includes those files.
        for ($d = 0; $d -le $maxAncestorDepth; $d++) {
            if ($d -eq 0) {
                $folder = $rootTrim
            } else {
                $folder = $rootTrim + '\' + ($parts[0..($d-1)] -join '\')
            }
            if (-not $sizes.ContainsKey($folder)) { $sizes[$folder] = [int64]0; $counts[$folder] = 0 }
            $sizes[$folder]  += $_.Length
            $counts[$folder] += 1
        }
    }

    if ($errs.Count -gt 0) {
        Write-Warning ("Skipped {0} entries (permission denied or path too long)" -f $errs.Count)
    }

    $results = foreach ($k in $sizes.Keys) {
        [pscustomobject]@{
            ComputerName = $env:COMPUTERNAME
            Path         = $k
            SizeGB       = [math]::Round($sizes[$k] / 1GB, 2)
            SizeMB       = [math]::Round($sizes[$k] / 1MB, 1)
            SizeBytes    = $sizes[$k]
            FileCount    = $counts[$k]
        }
    }

    $results | Sort-Object SizeBytes -Descending | Select-Object -First $TopN
} -ErrorAction Stop
