<#
.SYNOPSIS
  Switch user on a remote workstation: disconnect the active console session so the
  logon screen is shown, WITHOUT signing the user out. The session is preserved.
.NOTES
  Emits { ComputerName, User, SessionId, Locked, Reason } (keeps the original
  ComputerName/Locked columns).

  Why not rundll32 LockWorkStation: over WinRM the scriptblock runs in the target's
  non-interactive Session 0, and LockWorkStation only affects the caller's own
  (invisible) window station -- so it never locks the logged-on console user yet used
  to report Locked=$true (false success). On a loopback target the in-process shim ran
  it in the OPERATOR'S session, locking the operator's own machine.

  Instead we use quser.exe + tsdiscon.exe over /server (same pattern as
  logoff-current-user.ps1): find the Active console session on the target and
  disconnect it to the logon screen. This is a Terminal-Services control operation, so
  it is not bound to Session 0, and Locked is derived from tsdiscon's real exit code.
#>
param(
    [Parameter(Mandatory)] [string] $ComputerName,
    [string] $UserName
)

$ErrorActionPreference = 'Stop'
# quser/tsdiscon return non-zero for benign cases; stop PS7 from promoting a native
# non-zero exit into a terminating error before we can inspect $LASTEXITCODE ourselves.
$PSNativeCommandUseErrorActionPreference = $false

# Loopback guard (finding 1): the orchestrator collapses every local-machine alias to
# '.'. Acting on the local box would disconnect/lock the OPERATOR'S own console session
# (e.g. a fleet run that includes the local machine, or --target localhost). Refuse it;
# the operator can press Win+L to lock their own machine.
$isLocalTarget = [string]::IsNullOrWhiteSpace($ComputerName) -or
                 $ComputerName -eq '.' -or $ComputerName -ieq 'localhost' -or
                 $ComputerName -eq '127.0.0.1' -or
                 ($ComputerName.Split('.')[0]) -ieq $env:COMPUTERNAME
if ($isLocalTarget) {
    Write-Warning 'Refusing to switch-user the local operator session (would lock this machine). Use Win+L instead.'
    return [pscustomobject]@{
        ComputerName = $env:COMPUTERNAME
        User         = $null
        SessionId    = $null
        Locked       = $false
        Reason       = 'Refused: target is the local operator machine; use Win+L to lock it manually.'
    }
}

# Find the active console session on the target (run from this box via /server, so we
# are not subject to the WinRM Session-0 limitation).
$raw = & quser.exe /server:$ComputerName 2>&1
if ($LASTEXITCODE -ne 0) {
    if ($raw -match 'No User exists') {
        Write-Warning "No interactive sessions on $ComputerName; nothing to switch."
        return [pscustomobject]@{
            ComputerName = $ComputerName
            User         = $null
            SessionId    = $null
            Locked       = $false
            Reason       = 'No interactive user session is logged on.'
        }
    }
    throw "quser failed on ${ComputerName}: $($raw -join ' ')"
}

# The Active row is the interactive console session. Disconnected sessions are already
# at the logon screen, so there is nothing to switch for them.
$lines = $raw | Select-Object -Skip 1
$activeLine = $lines | Select-String -Pattern '\sActive\s' | Select-Object -First 1
if (-not $activeLine) {
    Write-Warning "No Active console session found on $ComputerName."
    return [pscustomobject]@{
        ComputerName = $ComputerName
        User         = $null
        SessionId    = $null
        Locked       = $false
        Reason       = 'No Active console session to switch.'
    }
}

# Active row columns: USERNAME / SESSIONNAME / ID / STATE / ...  (the '>' marks the
# current session; strip it). The SESSIONID is the 3rd whitespace-delimited token.
$clean    = $activeLine.Line.TrimStart('>', ' ')
$parts    = @($clean -split '\s{2,}' | ForEach-Object { $_.Trim() })
$sessUser = $parts[0]
$sessionId = if ($parts[1] -match '^\d+$') { $parts[1] } else { $parts[2] }

Write-Information "Disconnecting session $sessionId ($sessUser) on $ComputerName to show the logon screen..."
$out = & tsdiscon.exe $sessionId /server:$ComputerName 2>&1
if ($LASTEXITCODE -ne 0) {
    throw "tsdiscon failed on $ComputerName (session $sessionId): $($out -join ' ')"
}

[pscustomobject]@{
    ComputerName = $ComputerName
    User         = $sessUser
    SessionId    = $sessionId
    Locked       = $true
    Reason       = 'Session disconnected; logon screen shown, user session preserved.'
}
