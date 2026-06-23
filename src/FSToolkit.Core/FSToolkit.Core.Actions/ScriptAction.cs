using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace FSToolkit.Core.Actions;

public abstract class ScriptAction : IAction
{
	public abstract string Id { get; }

	public abstract string DisplayName { get; }

	public abstract string Description { get; }

	public abstract string Category { get; }

	public virtual bool RequiresConfirmation => false;

	public virtual bool RequiresTarget => true;

	public virtual bool IsSensitive => false;

	public virtual IReadOnlyList<ActionParameter> Parameters => Array.Empty<ActionParameter>();

	protected abstract string ScriptRelativePath { get; }

	protected virtual IReadOnlyDictionary<string, object?> BuildScriptParameters(ActionContext ctx)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase) { ["ComputerName"] = ctx.TargetComputer };
		if (!string.IsNullOrWhiteSpace(ctx.TargetUser))
		{
			dictionary["UserName"] = ctx.TargetUser;
		}
		foreach (ActionParameter parameter in Parameters)
		{
			if (ctx.Parameters.TryGetValue(parameter.Name, out object value))
			{
				dictionary[parameter.Name] = value;
			}
		}
		return dictionary;
	}

	protected virtual string BuildSummary(IReadOnlyList<object> results)
	{
		return results.Count switch
		{
			0 => "Completed", 
			1 => "Completed: 1 result", 
			_ => $"Completed: {results.Count} results", 
		};
	}

	public async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken ct)
	{
		Stopwatch sw = Stopwatch.StartNew();
		try
		{
			string scriptPath = ScriptResolver.Resolve(ScriptRelativePath);
			IReadOnlyDictionary<string, object> parameters = BuildScriptParameters(context);
			IReadOnlyList<object> readOnlyList = await context.PowerShell.InvokeScriptFileAsync(scriptPath, parameters, context.Output, ct);
			return ActionResult.Success(BuildSummary(readOnlyList), sw.Elapsed, readOnlyList);
		}
		catch (OperationCanceledException)
		{
			return ActionResult.Cancelled(sw.Elapsed);
		}
		catch (Exception ex2)
		{
			context.Output.Report(new ActionOutput(DateTimeOffset.Now, ActionOutputKind.Error, ex2.Message));
			return ActionResult.Failure("Failed: " + ex2.Message, sw.Elapsed, ex2);
		}
	}
}
