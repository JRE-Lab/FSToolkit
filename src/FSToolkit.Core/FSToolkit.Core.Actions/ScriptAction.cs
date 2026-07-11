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
				dictionary[parameter.Name] = CoerceParameter(value, parameter.Kind);
			}
		}
		return dictionary;
	}

	// The CLI (--param key=value) and the GUI parameter prompt both hand parameter values in as
	// raw strings. Binding a string to a PowerShell [bool]/[int] script parameter throws a
	// ParameterBindingArgumentTransformationException before the script ever runs, so e.g.
	// `--param IncludeDisabled=true` used to fail the whole action. Coerce by the declared
	// ActionParameterKind so typed script params bind. Values that are already the right CLR type
	// (GUI checkbox, spinner) pass through untouched; unparseable values are left as-is so the
	// PowerShell binder produces its normal error rather than us swallowing it.
	private static object? CoerceParameter(object? value, ActionParameterKind kind)
	{
		if (value == null)
		{
			return null;
		}
		switch (kind)
		{
			case ActionParameterKind.Boolean:
			{
				if (value is bool)
				{
					return value;
				}
				string s = value.ToString()?.Trim() ?? "";
				if (bool.TryParse(s, out bool b))
				{
					return b;
				}
				if (s == "1" || s.Equals("yes", StringComparison.OrdinalIgnoreCase) || s.Equals("on", StringComparison.OrdinalIgnoreCase) || s.Equals("y", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (s == "0" || s == "" || s.Equals("no", StringComparison.OrdinalIgnoreCase) || s.Equals("off", StringComparison.OrdinalIgnoreCase) || s.Equals("n", StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}
				return value;
			}
			case ActionParameterKind.Integer:
			{
				if (value is int || value is long)
				{
					return value;
				}
				string s2 = value.ToString()?.Trim() ?? "";
				if (int.TryParse(s2, out int i))
				{
					return i;
				}
				return value;
			}
			default:
				return value;
		}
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
