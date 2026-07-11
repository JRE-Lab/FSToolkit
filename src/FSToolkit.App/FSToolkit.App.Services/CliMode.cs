using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Binding;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core;
using FSToolkit.Core.Actions;
using FSToolkit.Core.Audit;
using FSToolkit.Core.PowerShell;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Sinks.File;

namespace FSToolkit.App.Services;

internal static class CliMode
{
	private const int ATTACH_PARENT_PROCESS = -1;

	public static bool IsCliInvocation(string[] args)
	{
		return args.Length != 0;
	}

	public static async Task<int> RunAsync(string[] args)
	{
		AttachParentConsole();
		ConfigureSerilog();
		Option<bool> val = new Option<bool>("--list", "List every registered action as JSON and exit.");
		Option<string> val2 = new Option<string>("--run", "Action ID to run (e.g. diag.ping).");
		Option<string> val3 = new Option<string>("--target", "Target computer name.");
		Option<string> val4 = new Option<string>("--user", "Optional target user.");
		Option<string[]> obj = new Option<string[]>("--param", "Action parameter as key=value. Repeatable.");
		((Option)obj).AllowMultipleArgumentsPerToken = false;
		Option<string[]> val5 = obj;
		Option<bool> val6 = new Option<bool>("--json", "Emit the result as JSON instead of human-readable text.");
		RootCommand val7 = new RootCommand("FSToolkit.Next — headless action runner");
		((Command)val7).Add((Option)(object)val);
		((Command)val7).Add((Option)(object)val2);
		((Command)val7).Add((Option)(object)val3);
		((Command)val7).Add((Option)(object)val4);
		((Command)val7).Add((Option)(object)val5);
		((Command)val7).Add((Option)(object)val6);
		Handler.SetHandler<bool, string, string, string, string[], bool>((Command)val7, (Func<bool, string, string, string, string[], bool, Task>)async delegate(bool list, string run, string target, string user, string[] parms, bool json)
		{
			try
			{
				if (list)
				{
					PrintActionList();
					Environment.ExitCode = 0;
				}
				else if (string.IsNullOrWhiteSpace(run))
				{
					Console.Error.WriteLine("Error: provide --run <action-id> or --list.");
					Environment.ExitCode = 2;
				}
				else
				{
					Environment.ExitCode = await RunActionAsync(run, target, user, parms, json);
				}
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine("Error: " + ex.Message);
				Environment.ExitCode = 1;
			}
		}, (IValueDescriptor<bool>)(object)val, (IValueDescriptor<string>)(object)val2, (IValueDescriptor<string>)(object)val3, (IValueDescriptor<string>)(object)val4, (IValueDescriptor<string[]>)(object)val5, (IValueDescriptor<bool>)(object)val6);
		return await CommandExtensions.InvokeAsync((Command)val7, args, (IConsole)null);
	}

	private static void PrintActionList()
	{
		Console.WriteLine(JsonSerializer.Serialize(from a in ActionRegistry.FromAssembly(typeof(IAction).Assembly).All
			orderby a.Category, a.Id
			select new
			{
				Id = a.Id,
				DisplayName = a.DisplayName,
				Category = a.Category,
				RequiresConfirmation = a.RequiresConfirmation,
				RequiresTarget = a.RequiresTarget,
				IsSensitive = a.IsSensitive,
				Parameters = a.Parameters.Select(delegate(ActionParameter p)
				{
					//IL_000d: Unknown result type (might be due to invalid IL or missing references)
					//IL_0012: Unknown result type (might be due to invalid IL or missing references)
					string name = p.Name;
					string label = p.Label;
					ActionParameterKind kind = p.Kind;
					return new
					{
						Name = name,
						Label = label,
						Kind = kind.ToString(),
						Required = p.Required,
						DefaultValue = p.DefaultValue
					};
				}).ToArray()
			}, new JsonSerializerOptions
		{
			WriteIndented = true
		}));
	}

	private static async Task<int> RunActionAsync(string actionId, string? target, string? user, string[] parms, bool json)
	{
		ActionRegistry val = ActionRegistry.FromAssembly(typeof(IAction).Assembly);
		IAction action = val.Find(actionId);
		if (action == null)
		{
			Console.Error.WriteLine("Unknown action: " + actionId + ". Use --list to see available IDs.");
			return 3;
		}
		if (action.RequiresTarget && string.IsNullOrWhiteSpace(target))
		{
			Console.Error.WriteLine("Action '" + actionId + "' requires --target.");
			return 4;
		}
		Dictionary<string, object?> paramDict = ParseParams(parms);
		PowerShellHost ps = new PowerShellHost(1, 2);
		int result;
		try
		{
			AuditLogger audit = await AuditLogger.CreateAsync(PortableMode.AuditDbPath);
			int num;
			try
			{
				SerilogLoggerFactory factory = new SerilogLoggerFactory(Log.Logger, false, (LoggerProviderCollection)null);
				ActionOrchestrator val2 = new ActionOrchestrator(ps, audit, ((ILoggerFactory)factory).CreateLogger<ActionOrchestrator>());
				Progress<ActionOutput> progress = new Progress<ActionOutput>(delegate(ActionOutput o)
				{
					//IL_0025: Unknown result type (might be due to invalid IL or missing references)
					if (!json)
					{
						Console.Error.WriteLine($"[{o.Kind}] {o.Text}");
					}
				});
				InvocationRequest val3 = new InvocationRequest();
				val3.Operator = (Environment.UserName);
				val3.Source = ((AuditSource)0);
				val3.SessionId = (Guid.NewGuid().ToString("n"));
				val3.TargetComputer = (string.IsNullOrWhiteSpace(target) ? null : target);
				val3.TargetUser = (string.IsNullOrWhiteSpace(user) ? null : user);
				val3.Parameters = ((IReadOnlyDictionary<string, object>)paramDict);
				InvocationRequest val4 = val3;
				ActionResult val5 = await val2.ExecuteAsync(action, val4, (IProgress<ActionOutput>)progress, CancellationToken.None);
				if (json)
				{
					Console.WriteLine(JsonSerializer.Serialize(new
					{
						action = actionId,
						target = target,
						Status = val5.Status,
						Summary = val5.Summary,
						DurationMs = (long)val5.Duration.TotalMilliseconds,
						data = ToJsonFriendly(val5.Data)
					}, new JsonSerializerOptions
					{
						WriteIndented = true
					}));
				}
				else
				{
					Console.WriteLine($"{val5.Status}: {val5.Summary} ({val5.Duration.TotalMilliseconds:F0} ms)");
					if (val5.Data != null)
					{
						foreach (object datum in val5.Data)
						{
							Console.WriteLine(datum);
						}
					}
				}
				num = (((int)val5.Status != 0) ? 5 : 0);
			}
			finally
			{
				if (audit != null)
				{
					await audit.DisposeAsync();
				}
			}
			result = num;
		}
		finally
		{
			if (ps != null)
			{
				await ps.DisposeAsync();
			}
		}
		return result;
	}

	private static Dictionary<string, object?> ParseParams(string[] rawParams)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		string[] array = rawParams ?? Array.Empty<string>();
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			if (num > 0)
			{
				string key = text.Substring(0, num).Trim();
				string value = text.Substring(num + 1);
				dictionary[key] = value;
			}
		}
		return dictionary;
	}

	// Converts action result rows (often live PowerShell PSObjects) into plain dictionaries/lists/scalars
	// before JSON serialization. Serializing a PSObject directly makes System.Text.Json walk its
	// self-referential member graph (Members -> ... -> OverloadDefinitions) and throw a cycle/depth error,
	// which previously made `--run ... --json` fail with exit 1 for most actions. Reflection-based so this
	// project needs no System.Management.Automation reference.
	private static object? ToJsonFriendly(object? value, int depth = 0)
	{
		if (value == null)
		{
			return null;
		}
		if (depth > 32)
		{
			return value.ToString();
		}
		Type t = value.GetType();
		if (value is string || t.IsPrimitive || value is decimal || value is DateTime || value is DateTimeOffset || value is Guid)
		{
			return value;
		}
		if (t.FullName == "System.Management.Automation.PSObject")
		{
			object? baseObj = t.GetProperty("BaseObject")?.GetValue(value);
			if (baseObj != null)
			{
				Type bt = baseObj.GetType();
				if (bt.IsPrimitive || baseObj is string || baseObj is decimal || baseObj is DateTime || baseObj is DateTimeOffset)
				{
					return baseObj;
				}
			}
			Dictionary<string, object?> psDict = new Dictionary<string, object?>();
			if (t.GetProperty("Properties")?.GetValue(value) is System.Collections.IEnumerable members)
			{
				foreach (object member in members)
				{
					if (member == null)
					{
						continue;
					}
					Type mt = member.GetType();
					string? name = mt.GetProperty("Name")?.GetValue(member)?.ToString();
					if (name == null)
					{
						continue;
					}
					object? mv;
					try { mv = mt.GetProperty("Value")?.GetValue(member); } catch { mv = null; }
					psDict[name] = ToJsonFriendly(mv, depth + 1);
				}
			}
			return psDict;
		}
		if (value is System.Collections.IDictionary dictionary)
		{
			Dictionary<string, object?> dd = new Dictionary<string, object?>();
			foreach (System.Collections.DictionaryEntry kv in dictionary)
			{
				dd[kv.Key?.ToString() ?? ""] = ToJsonFriendly(kv.Value, depth + 1);
			}
			return dd;
		}
		if (value is System.Collections.IEnumerable en)
		{
			List<object?> list = new List<object?>();
			foreach (object item in en)
			{
				list.Add(ToJsonFriendly(item, depth + 1));
			}
			return list;
		}
		return value.ToString();
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool AttachConsole(int dwProcessId);

	private static void AttachParentConsole()
	{
		try
		{
			AttachConsole(-1);
		}
		catch
		{
		}
	}

	private static void ConfigureSerilog()
	{
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		if (((object)Log.Logger).GetType().Name == "SilentLogger" || Log.Logger == Logger.None)
		{
			Directory.CreateDirectory(PortableMode.LogsDirectory);
			LoggerSinkConfiguration writeTo = new LoggerConfiguration().MinimumLevel.Information().MinimumLevel.Override("Microsoft", (LogEventLevel)3).Enrich.FromLogContext().WriteTo;
			string text = Path.Combine(PortableMode.LogsDirectory, "fstoolkit-.log");
			int? num = 30;
			Log.Logger = (Serilog.ILogger)(object)FileLoggerConfigurationExtensions.File(writeTo, text, (LogEventLevel)0, "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}", (IFormatProvider)null, (long?)1073741824L, (LoggingLevelSwitch)null, false, false, (TimeSpan?)null, (RollingInterval)3, false, num, (Encoding)null, (FileLifecycleHooks)null, (TimeSpan?)null).CreateLogger();
		}
	}
}
