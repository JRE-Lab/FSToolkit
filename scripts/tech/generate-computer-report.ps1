<#
.SYNOPSIS Produce a one-page HTML hardware/software report for the target.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [string]$OutputPath
)
$ErrorActionPreference = 'Stop'

# Resolve output path: blank, or a literal "$env:..." string passed by the caller, both fall back
# to the real temp dir. (A param default of $env:TEMP breaks when passed as an unexpanded string.)
if ([string]::IsNullOrWhiteSpace($OutputPath) -or $OutputPath -like '*$env:*') {
    $OutputPath = [System.IO.Path]::GetTempPath()
}
if (-not (Test-Path $OutputPath)) { New-Item -ItemType Directory -Path $OutputPath -Force | Out-Null }

$reportFile = Join-Path $OutputPath "ComputerReport_${ComputerName}_$(Get-Date -Format 'yyyyMMdd-HHmmss').html"

Write-Information "Gathering system data from $ComputerName..." -InformationAction Continue
$session = New-CimSession -ComputerName $ComputerName -ErrorAction Stop
try {
    $cs   = Get-CimInstance -CimSession $session -ClassName Win32_ComputerSystem
    $os   = Get-CimInstance -CimSession $session -ClassName Win32_OperatingSystem
    $bios = Get-CimInstance -CimSession $session -ClassName Win32_BIOS
    $cpu  = Get-CimInstance -CimSession $session -ClassName Win32_Processor
    $mem  = Get-CimInstance -CimSession $session -ClassName Win32_PhysicalMemory
    $disks= Get-CimInstance -CimSession $session -ClassName Win32_LogicalDisk -Filter 'DriveType=3'
}
finally { Remove-CimSession -CimSession $session -ErrorAction SilentlyContinue }

Write-Information "Writing report to $reportFile..." -InformationAction Continue

$rows = @(
    "<tr><th>Computer Name</th><td>$ComputerName</td></tr>"
    "<tr><th>Manufacturer / Model</th><td>$($cs.Manufacturer) $($cs.Model)</td></tr>"
    "<tr><th>Serial</th><td>$($bios.SerialNumber)</td></tr>"
    "<tr><th>BIOS</th><td>$($bios.SMBIOSBIOSVersion)</td></tr>"
    "<tr><th>OS</th><td>$($os.Caption) build $($os.BuildNumber)</td></tr>"
    "<tr><th>Last boot</th><td>$($os.LastBootUpTime)</td></tr>"
    "<tr><th>CPU</th><td>$($cpu.Name)</td></tr>"
    "<tr><th>RAM</th><td>$([math]::Round($cs.TotalPhysicalMemory/1GB,1)) GB ($($mem.Count) modules)</td></tr>"
)
foreach ($d in $disks) {
    $free = [math]::Round($d.FreeSpace/1GB,1)
    $size = [math]::Round($d.Size/1GB,1)
    $rows += "<tr><th>Drive $($d.DeviceID)</th><td>$free GB free of $size GB</td></tr>"
}

$html = @"
<!doctype html>
<meta charset="utf-8">
<title>Computer report — $ComputerName</title>
<style>
body{font-family:Segoe UI,sans-serif;margin:32px;color:#111}
h1{font-weight:500;font-size:22px}
table{border-collapse:collapse;width:100%;max-width:780px;margin-top:16px}
th,td{text-align:left;padding:8px 12px;border-bottom:1px solid #e0e0e0;font-size:13px}
th{background:#f5f5f5;width:220px;font-weight:500}
</style>
<h1>Computer report — $ComputerName</h1>
<p style="color:#666;font-size:12px">Generated $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') by FSToolkit.Next</p>
<table>
$($rows -join "`n")
</table>
"@

Set-Content -Path $reportFile -Value $html -Encoding UTF8
[pscustomobject]@{ ComputerName = $ComputerName; ReportPath = $reportFile }
