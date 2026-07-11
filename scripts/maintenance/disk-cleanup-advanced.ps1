<#
.SYNOPSIS Run cleanmgr on SAFE handlers, clear common temp folders, run WinSxS component cleanup.
.NOTES
  cleanmgr is driven only over an allow-list of non-user-data handlers. The previous version set
  StateFlags on EVERY VolumeCaches handler, which force-enabled Downloads Folder, Recycle Bin, and
  Previous Installations (Windows.old) — handlers the cleanmgr UI leaves unchecked by default because
  they delete user data. Those are deliberately excluded here so the cleanup can never destroy files
  the operator did not choose.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ScriptBlock {
    $handlers = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches'
    $flagId = '0100'
    $flagName = "StateFlags$flagId"

    # Handlers that delete USER data — never auto-enable these.
    $excluded = @(
        'DownloadsFolder',
        'Recycle Bin',
        'Previous Installations',
        'BranchCache'
    )

    # Enable cleanmgr only for the safe handlers; explicitly DISABLE the excluded ones so a
    # previously-set StateFlags (e.g. from an earlier bad run) cannot cause data loss now.
    $enabledHandlers = @()
    Get-ChildItem $handlers -ErrorAction SilentlyContinue | ForEach-Object {
        $name = $_.PSChildName
        if ($excluded -contains $name) {
            Set-ItemProperty -Path $_.PsPath -Name $flagName -Value 0 -Type DWord -ErrorAction SilentlyContinue
        } else {
            Set-ItemProperty -Path $_.PsPath -Name $flagName -Value 2 -Type DWord -ErrorAction SilentlyContinue
            $enabledHandlers += $name
        }
    }

    Write-Information 'Running cleanmgr (safe handlers only)...' -InformationAction Continue
    $proc = Start-Process -FilePath 'cleanmgr.exe' -ArgumentList "/sagerun:$flagId" -Wait -WindowStyle Hidden -PassThru
    $cmgrRan = ($proc.ExitCode -eq 0)

    # Clear common temp locations regardless. Count paths that actually had content removed.
    $tempPaths = @(
        "$env:WINDIR\Temp\*",
        "$env:LOCALAPPDATA\Temp\*",
        "$env:WINDIR\Prefetch\*"
    )
    $cleaned = 0
    foreach ($p in $tempPaths) {
        $hadItems = @(Get-ChildItem -Path $p -Force -ErrorAction SilentlyContinue).Count -gt 0
        Remove-Item -Path $p -Recurse -Force -ErrorAction SilentlyContinue
        if ($hadItems) { $cleaned++ }
    }

    # WinSxS cleanup (can free 5-20GB)
    Write-Information 'Running DISM component cleanup...' -InformationAction Continue
    & dism.exe /online /cleanup-image /startcomponentcleanup /resetbase | Out-Null
    $winSxSCleaned = ($LASTEXITCODE -eq 0)

    $free = (Get-PSDrive C).Free / 1GB
    # Return the full result table even when cleanmgr failed — the temp/WinSxS work still happened,
    # and FreeGBAfter/TempPathsCleaned are useful. Surface the cleanmgr failure as a warning, not a
    # thrown terminating error that would discard this object.
    if (-not $cmgrRan) {
        Write-Warning "cleanmgr returned a non-zero exit code ($($proc.ExitCode)); temp/WinSxS cleanup still ran."
    }
    [pscustomobject]@{
        ComputerName     = $env:COMPUTERNAME
        CmgrRan          = $cmgrRan
        HandlersEnabled  = $enabledHandlers.Count
        WinSxSCleaned    = $winSxSCleaned
        TempPathsCleaned = $cleaned
        FreeGBAfter      = [math]::Round($free, 1)
    }
} -ErrorAction Stop
