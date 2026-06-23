using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.Services;

internal sealed class AdHocShellAction : IAction
{
	public static readonly AdHocShellAction Instance = new AdHocShellAction();

	public string Id => "tech.adhoc-shell";

	public string DisplayName => "Ad-hoc PowerShell";

	public string Description => "Arbitrary PowerShell command run via the in-app shell window.";

	public string Category => "Hidden";

	public bool RequiresConfirmation => false;

	public bool RequiresTarget => false;

	public bool IsSensitive => true;

	public IReadOnlyList<ActionParameter> Parameters { get; } = (IReadOnlyList<ActionParameter>)(object)new ActionParameter[1]
	{
		new ActionParameter("Command", "PowerShell command", (ActionParameterKind)6, true, (string)null, (string)null, (IReadOnlyList<string>)null)
	};


	public async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken ct)
	{
		Stopwatch sw = Stopwatch.StartNew();
		try
		{
			string paramString = context.GetParamString("Command", "");
			if (string.IsNullOrWhiteSpace(paramString))
			{
				return ActionResult.Failure("No command provided", sw.Elapsed, (Exception)null);
			}
			string text = (string.IsNullOrWhiteSpace(context.TargetComputer) ? paramString : $"Invoke-Command -ComputerName '{context.TargetComputer.Replace("'", "''")}' -ScriptBlock {{ {paramString} }}");
			IReadOnlyList<object> readOnlyList = await context.PowerShell.InvokeScriptAsync(text, (IReadOnlyDictionary<string, object>)null, context.Output, ct);
			return ActionResult.Success($"Completed: {readOnlyList.Count} result(s)", sw.Elapsed, readOnlyList);
		}
		catch (OperationCanceledException)
		{
			return ActionResult.Cancelled(sw.Elapsed);
		}
		catch (Exception ex2)
		{
			context.Output.Report(new ActionOutput(DateTimeOffset.Now, (ActionOutputKind)2, ex2.Message));
			return ActionResult.Failure("Failed: " + ex2.Message, sw.Elapsed, ex2);
		}
	}
}
