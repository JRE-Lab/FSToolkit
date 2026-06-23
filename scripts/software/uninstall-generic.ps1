<#
.SYNOPSIS Generic "uninstall by DisplayName match" helper — internal, shared by product-specific scripts.
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [string]$UserName,
    [Parameter(Mandatory)][string]$ProductName
)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $ProductName -ScriptBlock {
    param($pattern)
    $hives = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )
    $matched = Get-ItemProperty -Path $hives -ErrorAction SilentlyContinue |
               Where-Object { $_.DisplayName -like $pattern -and $_.UninstallString }

    if (-not $matched) {
        Write-Warning "No products matched '$pattern' on $env:COMPUTERNAME"
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Matched = 0 }
    }

    $removed = 0
    foreach ($p in $matched) {
        Write-Information "Uninstalling: $($p.DisplayName) [$($p.DisplayVersion)]" -InformationAction Continue
        $cmd = $p.UninstallString
        if ($cmd -match 'msiexec') {
            $cmd = $cmd -replace '/I', '/X' -replace ' /i', ' /x'
            & cmd /c "$cmd /qn /norestart" | Out-Null
        } else {
            # Best-effort silent — many installers accept /S or /silent or /quiet
            & cmd /c "$cmd /S" | Out-Null
        }
        if ($LASTEXITCODE -eq 0 -or $LASTEXITCODE -eq 3010) { $removed++ }
    }

    [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Pattern = $pattern; Matched = $matched.Count; Removed = $removed }
} -ErrorAction Stop
