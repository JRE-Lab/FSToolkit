<#
.SYNOPSIS Count + list pending Windows updates on the target.
.NOTES
  Robustness notes learned the hard way:
   * The WUA COM Search() is bounded with a wall-clock timeout (async BeginSearch, falling back to the
     synchronous Search) so a slow/unreachable WSUS can't block for minutes, and a persistent
     failure degrades into an informative row instead of a hard action failure.
   * On WSUS/SCCM-managed machines the searcher frequently returns updates whose per-update metadata
     (Title, KBArticleIDs, MaxDownloadSize, ...) is NOT in the local datastore yet: reading those
     properties throws "Element not found" (0x80070490) in EVERY host — PowerShell 7, Windows
     PowerShell, even cscript/VBScript, and whether run over WinRM or locally as SYSTEM. So each
     property is read defensively; when a title is unreadable the row still reports that a pending
     update exists (accurate count) with a clear "metadata not available" marker, rather than a
     silent all-null row. On a normally-synced machine the real titles come through unchanged.
  Output columns are unchanged: ComputerName, Title, Severity, RebootRequired, KB, SizeMB.
#>
param([Parameter(Mandatory)][string]$ComputerName, [string]$UserName, [int]$TimeoutSeconds = 120)
$ErrorActionPreference = 'Stop'

Invoke-Command -ComputerName $ComputerName -ArgumentList $TimeoutSeconds -ScriptBlock {
    param([int]$TimeoutSeconds)
    if ($TimeoutSeconds -le 0) { $TimeoutSeconds = 120 }

    $criteria  = 'IsInstalled=0 and Type=''Software'' and IsHidden=0'
    $result    = $null
    $scanError = $null

    for ($attempt = 1; $attempt -le 2 -and $null -eq $result; $attempt++) {
        try {
            $session  = New-Object -ComObject 'Microsoft.Update.Session'
            $searcher = $session.CreateUpdateSearcher()
            $job = $null
            try { $job = $searcher.BeginSearch($criteria, $null, $null) } catch { $job = $null }
            if ($null -ne $job) {
                $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
                while (-not $job.IsCompleted) {
                    if ((Get-Date) -gt $deadline) { try { $job.RequestAbort() } catch { }; throw "Windows Update scan timed out after $TimeoutSeconds seconds." }
                    Start-Sleep -Milliseconds 500
                }
                $result = $searcher.EndSearch($job)
            } else {
                $result = $searcher.Search($criteria)
            }
            $scanError = $null
        }
        catch {
            $scanError = $_.Exception.Message
            if ($attempt -lt 2) { Start-Sleep -Seconds 2 }
        }
    }

    if ($null -eq $result) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Title = "(scan failed: $scanError)"; Severity = ''; RebootRequired = $false; KB = ''; SizeMB = 0 }
    }

    # Read Updates.Count defensively (it is the one property that is reliably available).
    $count = 0
    try { $count = [int]$result.Updates.Count } catch { $count = 0 }
    if ($count -eq 0) {
        return [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Title = '(none pending)'; Severity = ''; RebootRequired = $false; KB = ''; SizeMB = 0 }
    }

    # Per-property defensive read: individual IUpdate members can throw "Element not found" when the
    # update's metadata is not locally synced. Never let one bad property blank out the whole row.
    function Get-Safe([scriptblock]$sb) { try { & $sb } catch { $null } }

    for ($i = 0; $i -lt $count; $i++) {
        $u = Get-Safe { $result.Updates.Item($i) }
        if ($null -eq $u) {
            [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Title = "(pending update $($i + 1) of $count — not readable)"; Severity = ''; RebootRequired = $false; KB = ''; SizeMB = 0 }
            continue
        }
        $title  = Get-Safe { [string]$u.Title }
        $sev    = Get-Safe { [string]$u.MsrcSeverity }
        $kb     = Get-Safe { (@($u.KBArticleIDs | Where-Object { $_ }) -join ', ') }
        $sizeMB = Get-Safe { [math]::Round(($u.MaxDownloadSize / 1MB), 1) }
        $reboot = Get-Safe { [bool]$u.RebootRequired }

        if ([string]::IsNullOrWhiteSpace($title)) {
            $title = "(pending update $($i + 1) of $count — metadata not available locally; WU/WSUS catalog not synced)"
        }

        [pscustomobject]@{
            ComputerName   = $env:COMPUTERNAME
            Title          = $title
            Severity       = if ($sev) { $sev } else { '' }
            RebootRequired = [bool]$reboot
            KB             = if ($kb) { $kb } else { '' }
            SizeMB         = if ($sizeMB) { $sizeMB } else { 0 }
        }
    }
} -ErrorAction Stop
