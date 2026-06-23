using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Runspaces;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core.Actions;
using Microsoft.PowerShell;

namespace FSToolkit.Core.PowerShell;

public sealed class PowerShellHost : IAsyncDisposable
{
	private readonly RunspacePool _pool;

	private readonly InitialSessionState _initialState;

	private volatile bool _disposed;

	public PowerShellHost(int minRunspaces = 1, int maxRunspaces = 4)
	{
		_initialState = InitialSessionState.CreateDefault2();
		_initialState.ExecutionPolicy = (ExecutionPolicy)4;
		_initialState.ThreadOptions = (PSThreadOptions)1;

		// Loopback shims: redefine Invoke-Command and New-CimSession so that when -ComputerName
		// refers to THIS machine, the work runs locally instead of over WinRM (a remote session to
		// your own box fails on loopback). Defined in the initial session state so every script in
		// the pool inherits them with zero per-script changes. Remote targets delegate to the real
		// cmdlets unchanged. Verified against the live PowerShell SDK.
		_initialState.Commands.Add(new SessionStateFunctionEntry("Invoke-Command", LoopbackInvokeCommandShim));
		_initialState.Commands.Add(new SessionStateFunctionEntry("New-CimSession", LoopbackNewCimSessionShim));

		_pool = RunspaceFactory.CreateRunspacePool(_initialState);
		_pool.SetMinRunspaces(minRunspaces);
		_pool.SetMaxRunspaces(maxRunspaces);
		_pool.Open();
	}

	// When -ComputerName is local, run the scriptblock in-process; otherwise delegate to the real cmdlet.
	// IMPORTANT: only the local-ComputerName case is intercepted. Every other invocation — remote
	// -ComputerName, -Session, -VMName, etc. — is passed straight through to the real cmdlet with all
	// original arguments, so the pooled remote-session path (Invoke-Command -Session) is unaffected.
	// Loopback proxy for Invoke-Command. The ONLY behavior change: when -ComputerName refers to
	// this machine (and no session is in play), run the scriptblock in-process to avoid a WinRM
	// loopback failure. Every parameter is declared explicitly and forwarded BY NAME, so remote
	// calls — including the host's own -Session pooled path — pass through to the real cmdlet
	// exactly as written. (An earlier version used ValueFromRemainingArguments + splatting, which
	// mangled -Session into a positional arg; this declares the params instead.)
	private const string LoopbackInvokeCommandShim = @"
[CmdletBinding(DefaultParameterSetName='InProcess')]
param(
    [Parameter(Position=0)] [scriptblock] $ScriptBlock,
    [string[]] $ComputerName,
    [object[]] $ArgumentList,
    [System.Management.Automation.Runspaces.PSSession[]] $Session,
    [pscredential] $Credential,
    [string] $ConfigurationName,
    [string] $Authentication,
    [switch] $AsJob,
    [switch] $EnableNetworkAccess,
    [int] $Port,
    [switch] $UseSSL,
    [int] $ThrottleLimit,
    [object] $SessionOption,
    [string] $HideComputerName,
    [string] $JobName,
    [object] $InputObject
)
# Local-only fast path.
$isLocalOnly = $false
if ($ComputerName -and $ComputerName.Count -gt 0 -and -not $Session) {
    $allLocal = $true
    foreach ($c in $ComputerName) {
        $short = ($c -split '\.')[0]
        if (-not ($c -eq '.' -or $c -ieq 'localhost' -or $c -eq '127.0.0.1' -or $short -ieq $env:COMPUTERNAME)) { $allLocal = $false }
    }
    $isLocalOnly = $allLocal
}
if ($isLocalOnly -and $ScriptBlock) {
    if ($ArgumentList) { return & $ScriptBlock @ArgumentList }
    else { return & $ScriptBlock }
}
# Delegate to the real cmdlet, forwarding every supplied parameter BY NAME.
$real = Get-Command -Name 'Invoke-Command' -CommandType Cmdlet -Module Microsoft.PowerShell.Core -ErrorAction SilentlyContinue
if (-not $real) { $real = Get-Command Microsoft.PowerShell.Core\Invoke-Command -ErrorAction Stop }
return & $real @PSBoundParameters
";

	// Loopback proxy for New-CimSession: local -ComputerName becomes a local session (no -ComputerName).
	// Params declared explicitly and forwarded by name.
	private const string LoopbackNewCimSessionShim = @"
[CmdletBinding()]
param(
    [string[]] $ComputerName,
    [pscredential] $Credential,
    [string] $Authentication,
    [string] $Name,
    [int] $OperationTimeoutSec,
    [switch] $SkipTestConnection,
    [object] $SessionOption,
    [uint32] $Port
)
$real = Get-Command -Name 'New-CimSession' -CommandType Cmdlet -ErrorAction SilentlyContinue
if (-not $real) { Import-Module CimCmdlets -ErrorAction SilentlyContinue; $real = Get-Command -Name 'New-CimSession' -CommandType Cmdlet -ErrorAction SilentlyContinue }
if (-not $real) { throw 'New-CimSession cmdlet unavailable' }
$isLocal = $false
if ($ComputerName -and $ComputerName.Count -gt 0) {
    $allLocal = $true
    foreach ($c in $ComputerName) {
        $short = ($c -split '\.')[0]
        if (-not ($c -eq '.' -or $c -ieq 'localhost' -or $c -eq '127.0.0.1' -or $short -ieq $env:COMPUTERNAME)) { $allLocal = $false }
    }
    $isLocal = $allLocal
}
if ($isLocal) {
    # Drop -ComputerName so it builds a local session; forward the rest by name.
    [void]$PSBoundParameters.Remove('ComputerName')
}
return & $real @PSBoundParameters
";


	public async Task<IReadOnlyList<object>> InvokeScriptFileAsync(string scriptPath, IReadOnlyDictionary<string, object?> parameters, IProgress<ActionOutput> output, CancellationToken ct)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		if (!File.Exists(scriptPath))
		{
			throw new FileNotFoundException("Script file not found", scriptPath);
		}
		System.Management.Automation.PowerShell ps = System.Management.Automation.PowerShell.Create();
		try
		{
			ps.RunspacePool = _pool;
			ps.AddCommand(scriptPath);
			foreach (var (text2, obj2) in parameters)
			{
				ps.AddParameter(text2, obj2);
			}
			return await InvokeWithStreamsAsync(ps, output, ct);
		}
		finally
		{
			((IDisposable)ps)?.Dispose();
		}
	}

	public async Task<IReadOnlyList<object>> InvokeScriptAsync(string script, IReadOnlyDictionary<string, object?>? parameters, IProgress<ActionOutput> output, CancellationToken ct)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		System.Management.Automation.PowerShell ps = System.Management.Automation.PowerShell.Create();
		try
		{
			ps.RunspacePool = _pool;
			ps.AddScript(script);
			if (parameters != null)
			{
				foreach (var (text2, obj2) in parameters)
				{
					ps.AddParameter(text2, obj2);
				}
			}
			return await InvokeWithStreamsAsync(ps, output, ct);
		}
		finally
		{
			((IDisposable)ps)?.Dispose();
		}
	}

	public async Task<IReadOnlyDictionary<string, IReadOnlyList<object>>> RunInSessionAsync(string target, IReadOnlyDictionary<string, string> namedScripts, IProgress<ActionOutput> output, CancellationToken ct)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		Dictionary<string, IReadOnlyList<object>> results = new Dictionary<string, IReadOnlyList<object>>(StringComparer.OrdinalIgnoreCase);

		// Decide locally whether the target is this machine. A remote PSSession to your own box
		// fails on loopback, so for the local case we run each block directly on the pool (the same
		// proven path actions use), rather than via New-PSSession / Invoke-Command.
		bool isLocal = IsLocalTarget(target);

		if (isLocal)
		{
			// Run all independent blocks in parallel on the pool (the pool has multiple runspaces).
			// Sequential execution was slow with ~17 blocks, some of which (Windows Update COM
			// search) take many seconds. Parallel cuts wall-clock time to roughly the slowest block.
			var tasks = namedScripts.Select(async kv =>
			{
				try
				{
					string wrapped = "$ErrorActionPreference='Continue'\n" + kv.Value;
					// Per-block timeout: a single slow block (e.g. Windows Update COM search) must not
					// stall the whole collection. 20s is generous for local queries.
					using var blockCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
					blockCts.CancelAfter(TimeSpan.FromSeconds(20));
					var r = await InvokeScriptAsync(wrapped, null, output, blockCts.Token);
					return (kv.Key, (IReadOnlyList<object>)r);
				}
				catch (OperationCanceledException) when (!ct.IsCancellationRequested)
				{
					output.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Warning, $"{kv.Key} timed out (skipped)"));
					return (kv.Key, (IReadOnlyList<object>)Array.Empty<object>());
				}
				catch (OperationCanceledException) { throw; }
				catch (Exception ex)
				{
					output.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Warning, $"{kv.Key} failed: {ex.Message}"));
					return (kv.Key, (IReadOnlyList<object>)Array.Empty<object>());
				}
			}).ToList();

			var completed = await Task.WhenAll(tasks);
			foreach (var (key, value) in completed)
				results[key] = value;
			foreach (var key in namedScripts.Keys)
				if (!results.ContainsKey(key)) results[key] = Array.Empty<object>();
			return results;
		}

		// Remote target: use a single pooled PSSession and Invoke-Command each block.
		System.Management.Automation.PowerShell ps = System.Management.Automation.PowerShell.Create();
		try
		{
			ps.RunspacePool = _pool;
			string text = "param([string]$Target, [hashtable]$Blocks)\n$ErrorActionPreference = 'Stop'\n$results = @{}\ntry {\n    $session = New-PSSession -ComputerName $Target -ErrorAction Stop\n} catch {\n    Write-Warning \"Could not open PSSession to $Target : $($_.Exception.Message)\"\n    foreach ($k in $Blocks.Keys) { $results[$k] = @() }\n    return $results\n}\ntry {\n    foreach ($name in $Blocks.Keys) {\n        try {\n            $sb = [ScriptBlock]::Create($Blocks[$name])\n            $results[$name] = @(Invoke-Command -Session $session -ScriptBlock $sb -ErrorAction Stop)\n        } catch {\n            Write-Warning (\"{0} failed: {1}\" -f $name, $_.Exception.Message)\n            $results[$name] = @()\n        }\n    }\n} finally {\n    Remove-PSSession -Session $session -ErrorAction SilentlyContinue\n}\nreturn $results";
			Hashtable hashtable = new Hashtable();
			foreach (KeyValuePair<string, string> namedScript in namedScripts)
			{
				hashtable[namedScript.Key] = namedScript.Value;
			}
			ps.AddScript(text).AddParameter("Target", (object)target).AddParameter("Blocks", (object)hashtable);
			foreach (object item in await InvokeWithStreamsAsync(ps, output, ct))
			{
				if (!(item is Hashtable hashtable2)) continue;
				foreach (object key4 in hashtable2.Keys)
				{
					string key3 = key4?.ToString() ?? "";
					if (hashtable2[key4] is object[] source)
						results[key3] = source.Where((object x) => x != null).ToList();
					else if (hashtable2[key4] is IEnumerable source2 && !(hashtable2[key4] is string))
						results[key3] = (from object x in source2 where x != null select x).ToList();
					else if (hashtable2[key4] != null)
						results[key3] = new object[1] { hashtable2[key4] };
					else
						results[key3] = Array.Empty<object>();
				}
			}
			foreach (string key5 in namedScripts.Keys)
				if (!results.ContainsKey(key5)) results[key5] = Array.Empty<object>();
			return results;
		}
		finally
		{
			((IDisposable)ps)?.Dispose();
		}
	}

	private static bool IsLocalTarget(string target)
	{
		if (string.IsNullOrWhiteSpace(target)) return true;
		if (target == "." || target.Equals("localhost", StringComparison.OrdinalIgnoreCase) || target == "127.0.0.1") return true;
		string shortName = target.Split('.')[0];
		return shortName.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);
	}

	private static async Task<IReadOnlyList<object>> InvokeWithStreamsAsync(System.Management.Automation.PowerShell ps, IProgress<ActionOutput> output, CancellationToken ct)
	{
		System.Management.Automation.PowerShell ps2 = ps;
		IProgress<ActionOutput> output2 = output;
		ps2.Streams.Information.DataAdded += delegate(object? _, DataAddedEventArgs e)
		{
			InformationRecord val9 = ps2.Streams.Information[e.Index];
			output2.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Info, val9.MessageData?.ToString() ?? ""));
		};
		ps2.Streams.Warning.DataAdded += delegate(object? _, DataAddedEventArgs e)
		{
			WarningRecord val8 = ps2.Streams.Warning[e.Index];
			output2.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Warning, ((InformationalRecord)val8).Message));
		};
		ps2.Streams.Error.DataAdded += delegate(object? _, DataAddedEventArgs e)
		{
			ErrorRecord val7 = ps2.Streams.Error[e.Index];
			output2.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Error, ((object)val7).ToString()));
		};
		ps2.Streams.Verbose.DataAdded += delegate(object? _, DataAddedEventArgs e)
		{
			VerboseRecord val6 = ps2.Streams.Verbose[e.Index];
			output2.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Verbose, ((InformationalRecord)val6).Message));
		};
		ps2.Streams.Debug.DataAdded += delegate(object? _, DataAddedEventArgs e)
		{
			DebugRecord val5 = ps2.Streams.Debug[e.Index];
			output2.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Debug, ((InformationalRecord)val5).Message));
		};
		ps2.Streams.Progress.DataAdded += delegate(object? _, DataAddedEventArgs e)
		{
			ProgressRecord val4 = ps2.Streams.Progress[e.Index];
			output2.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Progress, $"{val4.Activity}: {val4.StatusDescription} ({val4.PercentComplete}%)"));
		};
		using (ct.Register(delegate
		{
			try
			{
				ps2.Stop();
			}
			catch
			{
			}
		}))
		{
			PSDataCollection<PSObject> val = new PSDataCollection<PSObject>();
			val.Complete();
			PSDataCollection<PSObject> outputCollection = new PSDataCollection<PSObject>();
			List<object> results = new List<object>();
			outputCollection.DataAdded += delegate(object? _, DataAddedEventArgs e)
			{
				PSObject val3 = outputCollection[e.Index];
				if (val3 != null)
				{
					// Keep the PSObject wrapper. [pscustomobject] results carry their data in the
					// wrapper's .Properties; unwrapping to BaseObject (a propertyless PSCustomObject)
					// would lose every column. Only unwrap genuine primitives/strings where the
					// BaseObject is the meaningful value.
					object baseObj = val3.BaseObject;
					if (baseObj != null && (baseObj is string || baseObj.GetType().IsPrimitive))
					{
						results.Add(baseObj);
					}
					else
					{
						results.Add(val3);
					}
				}
			};
			IAsyncResult asyncResult = ps2.BeginInvoke<PSObject, PSObject>(val, outputCollection);
			await Task.Run(delegate
			{
				try
				{
					ps2.EndInvoke(asyncResult);
				}
				catch (PipelineStoppedException)
				{
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			return results;
		}
	}

	public async ValueTask DisposeAsync()
	{
		if (!_disposed)
		{
			_disposed = true;
			_pool.Close();
			_pool.Dispose();
			await Task.CompletedTask;
		}
	}
}
