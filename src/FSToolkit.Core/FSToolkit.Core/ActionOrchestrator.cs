using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core.Actions;
using FSToolkit.Core.Audit;
using FSToolkit.Core.PowerShell;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FSToolkit.Core;

public sealed class ActionOrchestrator
{
	private readonly PowerShellHost _ps;

	private readonly AuditLogger _audit;

	private readonly ILogger _logger;

	public ActionOrchestrator(PowerShellHost ps, AuditLogger audit, ILogger<ActionOrchestrator>? logger = null)
	{
		_ps = ps;
		_audit = audit;
		_logger = (ILogger)(((object)logger) ?? ((object)NullLogger.Instance));
	}

	public async Task<ActionResult> ExecuteAsync(IAction action, InvocationRequest request, IProgress<ActionOutput> output, CancellationToken ct)
	{
		InvocationRequest request2 = request;
		string invocationId = Guid.NewGuid().ToString("n");
		DateTimeOffset started = DateTimeOffset.UtcNow;
		List<string> list = (from p in action.Parameters
			where p.Required && !request2.Parameters.ContainsKey(p.Name)
			select p.Name).ToList();
		if (list.Count > 0)
		{
			string summary = "Missing required parameters: " + string.Join(", ", list);
			ActionResult failure = ActionResult.Failure(summary, TimeSpan.Zero);
			await WriteAuditAsync(action, request2, invocationId, started, failure);
			return failure;
		}
		ActionContext ctx = new ActionContext
		{
			InvocationId = invocationId,
			TargetComputer = NormalizeTarget(request2.TargetComputer ?? ""),
			TargetUser = request2.TargetUser,
			Operator = request2.Operator,
			Parameters = request2.Parameters,
			PowerShell = _ps,
			Output = output
		};
		output.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Info, "[" + action.Id + "] starting against " + ctx.TargetComputer));
		_logger.LogInformation("Action {ActionId} starting against {Target} operator={Operator} session={SessionId} invocation={InvocationId}", action.Id, ctx.TargetComputer, request2.Operator, request2.SessionId, invocationId);
		ActionResult result;
		try
		{
			result = await action.ExecuteAsync(ctx, ct);
		}
		catch (Exception ex)
		{
			result = ActionResult.Failure(FriendlyError(ex.Message, request2.TargetComputer ?? ""), DateTimeOffset.UtcNow - started, ex);
			_logger.LogError(ex, "Action {ActionId} threw unexpectedly against {Target} invocation={InvocationId}", action.Id, ctx.TargetComputer, invocationId);
		}
		if (result.Status == ActionResultStatus.Failure)
			{
				// Most actions RETURN a Failure result rather than throwing, so the catch above (which
				// already translates errors) never runs for them. Translate the failure summary here too
				// so the actionable WinRM / run-as-admin / module guidance reaches the operator.
				result = ActionResult.Failure(FriendlyError(result.Summary, request2.TargetComputer ?? ""), result.Duration, result.Error);
			}
			if (result.Status == ActionResultStatus.Success)
		{
			_logger.LogInformation("Action {ActionId} completed Status={Status} duration={DurationMs}ms target={Target} invocation={InvocationId}", action.Id, result.Status, (long)result.Duration.TotalMilliseconds, ctx.TargetComputer, invocationId);
		}
		else if (result.Status == ActionResultStatus.Failure)
		{
			_logger.LogWarning("Action {ActionId} failed duration={DurationMs}ms target={Target} summary={Summary} invocation={InvocationId}", action.Id, (long)result.Duration.TotalMilliseconds, ctx.TargetComputer, result.Summary, invocationId);
		}
		await WriteAuditAsync(action, request2, invocationId, started, result);
		return result;
	}

	// When the target is THIS machine, remoting to it by name is a WinRM loopback connection
	// that Windows blocks with "Access is denied" unless the process is elevated. Swapping the
	// target to "localhost" makes WinRM/CIM treat it as a true-local call and sidesteps the
	// UAC loopback restriction entirely. Detects local hostname, FQDN, and the machine's own IPs.
	private static string NormalizeTarget(string target)
	{
		if (string.IsNullOrWhiteSpace(target)) return target;
		string t = target.Trim();
		if (t == "." || t.Equals("localhost", StringComparison.OrdinalIgnoreCase) || t == "127.0.0.1" || t == "::1")
			return ".";
		try
		{
			string localHost = System.Environment.MachineName;
			if (t.Equals(localHost, StringComparison.OrdinalIgnoreCase))
				return ".";
			// strip domain suffix and compare short names (e.g. WS-1234.corp.example vs WS-1234)
			string shortName = t.Split('.')[0];
			if (shortName.Equals(localHost, StringComparison.OrdinalIgnoreCase))
				return ".";
			// compare against this machine's own IP addresses
			var localIps = System.Net.Dns.GetHostAddresses(localHost);
			foreach (var ip in localIps)
			{
				if (ip.ToString().Equals(t, StringComparison.OrdinalIgnoreCase))
					return ".";
			}
		}
		catch
		{
			// if anything in detection fails, just use the original target
		}
		return t;
	}

	// Translate raw WinRM / connection errors into actionable guidance for the operator.
	private static string FriendlyError(string raw, string target)
	{
		if (string.IsNullOrWhiteSpace(raw)) return raw;
		string lower = raw.ToLowerInvariant();
		if (lower.Contains("access is denied"))
		{
			return $"Access denied connecting to {target}. If this is your OWN machine, run FSToolkit as administrator. "
				 + "Otherwise confirm your account is a local administrator on the target. (Original: " + raw.Trim() + ")";
		}
		if (lower.Contains("cannot find") && lower.Contains("module"))
		{
			return "PowerShell built-in modules are missing. Make sure the 'Modules' folder sits next to FSToolkit.Next.exe. (Original: " + raw.Trim() + ")";
		}
		if (lower.Contains("winrm") && (lower.Contains("cannot") || lower.Contains("failed")))
		{
			return $"Could not reach {target} over WinRM. Confirm the target is online and PowerShell remoting is enabled there. (Original: " + raw.Trim() + ")";
		}
		if (lower.Contains("the rpc server is unavailable"))
		{
			return $"{target} is not reachable (RPC unavailable) — it may be offline, asleep, or blocked by firewall. (Original: " + raw.Trim() + ")";
		}
		return raw;
	}

	private async Task WriteAuditAsync(IAction action, InvocationRequest req, string invocationId, DateTimeOffset started, ActionResult result)
	{
		IAction action2 = action;
		Dictionary<string, object> parameters = req.Parameters.ToDictionary<KeyValuePair<string, object>, string, object>((KeyValuePair<string, object> kvp) => kvp.Key, delegate(KeyValuePair<string, object> kvp)
		{
			ActionParameter? actionParameter = action2.Parameters.FirstOrDefault((ActionParameter p) => p.Name.Equals(kvp.Key, StringComparison.OrdinalIgnoreCase));
			return ((object)actionParameter == null || actionParameter.Kind != ActionParameterKind.Password) ? kvp.Value : "[REDACTED]";
		});
		await _audit.LogAsync(new AuditEntry
		{
			TimestampUtc = started,
			Operator = req.Operator,
			Source = req.Source,
			SessionId = req.SessionId,
			InvocationId = invocationId,
			ActionId = action2.Id,
			ActionName = action2.DisplayName,
			TargetComputer = req.TargetComputer,
			TargetUser = req.TargetUser,
			Parameters = parameters,
			Status = result.Status.ToString(),
			Summary = result.Summary,
			DurationMs = (long)result.Duration.TotalMilliseconds,
			IsSensitive = action2.IsSensitive,
			ErrorMessage = result.Error?.ToString()
		});
	}
}
