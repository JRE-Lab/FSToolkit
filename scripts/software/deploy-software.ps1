<#
.SYNOPSIS
  Push an installer to a remote workstation and run it silently — the EUCToolkit / SCCM-style
  "deploy software" action.
.DESCRIPTION
  Two-stage deploy:
    1. Copy the installer (MSI / EXE) from the admin workstation to the target's admin share (C$).
    2. Execute it on the target via Invoke-Command with silent-install switches.

  Supports MSI (msiexec /i /qn) and EXE installers (pass your own silent args, e.g. /S, /quiet,
  /silent — these vary by vendor). Captures the exit code and reports success/failure.

  This is NOT a replacement for SCCM/Intune for fleet-wide, policy-governed deployment. It's for
  one-off / small-batch tech-driven installs where standing up a full SCCM package is overkill.
  For compliance-governed software, keep using SCCM.
.NOTES
  Requires admin rights on the target, C$ share reachable (SMB 445), and WinRM for the run stage.
  Exit code 0 = success, 3010 = success but reboot required, anything else = installer-specific error.
.PARAMETER InstallerPath
  Path to the .msi or .exe on the admin workstation.
.PARAMETER SilentArgs
  Silent-install arguments. For MSI this is auto-set to "/qn /norestart" unless overridden.
  For EXE you MUST supply the vendor's silent switch (e.g. "/S", "/quiet", "/silent /norestart").
.PARAMETER StagingDir
  Where on the target to stage the installer. Default: C:\Windows\Temp\FSDeploy.
.PARAMETER KeepInstaller
  If set, leaves the installer on the target after running. Default removes it.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName,
    [Parameter(Mandatory)] [string] $InstallerPath,
    [string] $SilentArgs = "",
    [string] $StagingDir = "C:\Windows\Temp\FSDeploy",
    [switch] $KeepInstaller
)
$ErrorActionPreference = 'Stop'

# ── 1. Validate source ────────────────────────────────────────────────
if (-not (Test-Path -LiteralPath $InstallerPath)) {
    throw "Installer not found on admin workstation: $InstallerPath"
}
$installer = Get-Item -LiteralPath $InstallerPath
$ext = $installer.Extension.ToLowerInvariant()
if ($ext -notin '.msi', '.exe') {
    throw "Installer must be .msi or .exe (got $ext)"
}

# Auto-set MSI silent args if not provided
if ($ext -eq '.msi' -and [string]::IsNullOrWhiteSpace($SilentArgs)) {
    $SilentArgs = "/qn /norestart"
}
if ($ext -eq '.exe' -and [string]::IsNullOrWhiteSpace($SilentArgs)) {
    Write-Warning "No -SilentArgs given for an EXE installer. It may launch interactively or fail. Supply the vendor silent switch (e.g. /S, /quiet)."
}

Write-Information "Deploying $($installer.Name) to $ComputerName" -InformationAction Continue

# ── 2. Stage installer to target admin share ──────────────────────────
# Loopback normalization: the framework passes '.' (and other local aliases) for the
# local machine. Building "\\.\C$\..." resolves to the Windows device namespace, not the
# admin share, so Copy-Item throws DirectoryNotFoundException. For a local target, stage
# straight to the plain local path instead of an admin-share UNC.
$isLocalTarget = [string]::IsNullOrWhiteSpace($ComputerName) -or
    $ComputerName -eq '.' -or
    $ComputerName -eq 'localhost' -or
    $ComputerName -eq '127.0.0.1' -or
    $ComputerName -eq $env:COMPUTERNAME

if ($isLocalTarget) {
    $uncDir = $StagingDir
} else {
    $stagingDrive = $StagingDir.Substring(0, 1)                # drive letter of StagingDir
    $stagingRel = $StagingDir.Substring(2).TrimStart('\')      # strip "<drive>:"
    $uncDir = "\\$ComputerName\$stagingDrive`$\$stagingRel"
}
$uncFile = Join-Path $uncDir $installer.Name

if (-not (Test-Path -LiteralPath $uncDir)) {
    New-Item -ItemType Directory -Path $uncDir -Force | Out-Null
}
Write-Information "Staging to $uncFile ..." -InformationAction Continue
Copy-Item -LiteralPath $installer.FullName -Destination $uncFile -Force

# Verify copy via hash
$srcHash = (Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256).Hash
$dstHash = (Get-FileHash -LiteralPath $uncFile -Algorithm SHA256).Hash
if ($srcHash -ne $dstHash) {
    throw "Hash mismatch after staging — copy may be corrupt. Aborting before install."
}
Write-Information "Staged and verified (SHA-256 match)." -InformationAction Continue

# ── 3. Execute on target ──────────────────────────────────────────────
$targetLocalPath = Join-Path $StagingDir $installer.Name
Write-Information "Running installer on $ComputerName ..." -InformationAction Continue

$result = Invoke-Command -ComputerName $ComputerName -ArgumentList $targetLocalPath, $ext, $SilentArgs, $KeepInstaller.IsPresent -ScriptBlock {
    param($path, $ext, $silentArgs, $keep)

    $startInfo = @{
        FilePath = if ($ext -eq '.msi') { "msiexec.exe" } else { $path }
        ArgumentList = if ($ext -eq '.msi') { "/i `"$path`" $silentArgs" } else { $silentArgs }
        Wait = $true
        PassThru = $true
        WindowStyle = 'Hidden'
    }
    # For EXE with no args, don't pass an empty ArgumentList (Start-Process rejects it)
    if ($ext -eq '.exe' -and [string]::IsNullOrWhiteSpace($silentArgs)) {
        $startInfo.Remove('ArgumentList')
    }

    $proc = Start-Process @startInfo
    $code = $proc.ExitCode

    # Cleanup
    if (-not $keep) {
        Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        ExitCode     = $code
        RebootNeeded = ($code -eq 3010)
        Success      = ($code -eq 0 -or $code -eq 3010)
    }
} -ErrorAction Stop

# ── 4. Report ─────────────────────────────────────────────────────────
$status = if ($result.Success) {
    if ($result.RebootNeeded) { "SUCCESS (reboot required)" } else { "SUCCESS" }
} else {
    "FAILED (exit code $($result.ExitCode))"
}

[pscustomobject]@{
    ComputerName = $result.ComputerName
    Installer    = $installer.Name
    ExitCode     = $result.ExitCode
    Status       = $status
}
