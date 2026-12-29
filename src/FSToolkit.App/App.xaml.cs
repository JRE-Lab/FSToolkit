using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBox = System.Windows.MessageBox;
using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FSToolkit.App.Services;
using FSToolkit.App.ViewModels;
using FSToolkit.Core;
using FSToolkit.Core.Actions;
using FSToolkit.Core.Audit;
using FSToolkit.Core.PowerShell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.File;
using Serilog.Sinks.SystemConsole.Themes;

namespace FSToolkit.App;

public partial class App : Application
{
	[Serializable]
	[CompilerGenerated]
	private sealed class _003C_003Ec
	{
		public static readonly _003C_003Ec _003C_003E9 = new _003C_003Ec();

		public static UnhandledExceptionEventHandler _003C_003E9__5_0;

		public static EventHandler<UnobservedTaskExceptionEventArgs> _003C_003E9__5_1;

		public static DispatcherUnhandledExceptionEventHandler _003C_003E9__5_2;

		public static Func<IServiceProvider, PowerShellHost> _003C_003E9__5_5;

		public static Func<IServiceProvider, AuditLogger> _003C_003E9__5_6;

		public static Func<IServiceProvider, ActionRegistry> _003C_003E9__5_7;

		public static Func<IServiceProvider, UserSettings> _003C_003E9__5_8;

		public static Action<IServiceCollection> _003C_003E9__5_4;

		internal void _003COnStartup_003Eb__5_0(object _, UnhandledExceptionEventArgs ev)
		{
			Log.Fatal<bool>(ev.ExceptionObject as Exception, "AppDomain unhandled exception (terminating={Terminating})", ev.IsTerminating);
		}

		internal void _003COnStartup_003Eb__5_1(object? _, UnobservedTaskExceptionEventArgs ev)
		{
			Log.Error((Exception)ev.Exception, "Unobserved task exception");
			ev.SetObserved();
		}

		internal void _003COnStartup_003Eb__5_2(object _, DispatcherUnhandledExceptionEventArgs ev)
		{
			//IL_006b: Unknown result type (might be due to invalid IL or missing references)
			Log.Error(ev.Exception, "WPF dispatcher unhandled exception");
			MessageBox.Show($"An unexpected error occurred:\n\n{ev.Exception.Message}\n\nSee {PortableMode.LogsDirectory} for details.", "FSToolkit.Next error", (MessageBoxButton)0, (MessageBoxImage)16);
			ev.Handled = true;
		}

		internal void _003COnStartup_003Eb__5_4(IServiceCollection svc)
		{
			svc.AddSingleton((Func<IServiceProvider, PowerShellHost>)((IServiceProvider _) => new PowerShellHost(2, 10)));
			svc.AddSingleton((IServiceProvider _) => AuditLogger.CreateAsync(PortableMode.AuditDbPath).GetAwaiter().GetResult());
			svc.AddSingleton<ActionOrchestrator>();
			svc.AddSingleton((IServiceProvider _) => ActionRegistry.FromAssembly(typeof(IAction).Assembly));
			svc.AddSingleton((IServiceProvider _) => UserSettings.LoadFromPath(PortableMode.SettingsPath));
			svc.AddSingleton<IDialogService, WpfDialogService>();
			svc.AddSingleton<PreflightService>();
			svc.AddSingleton<TargetOverviewService>();
			svc.AddSingleton<MainViewModel>();
			svc.AddTransient<FleetViewModel>();
			svc.AddSingleton<MainWindow>();
		}

		internal PowerShellHost _003COnStartup_003Eb__5_5(IServiceProvider _)
		{
			//IL_0002: Unknown result type (might be due to invalid IL or missing references)
			//IL_0008: Expected O, but got Unknown
			return new PowerShellHost(2, 10);
		}

		internal AuditLogger _003COnStartup_003Eb__5_6(IServiceProvider _)
		{
			return AuditLogger.CreateAsync(PortableMode.AuditDbPath).GetAwaiter().GetResult();
		}

		internal ActionRegistry _003COnStartup_003Eb__5_7(IServiceProvider _)
		{
			return ActionRegistry.FromAssembly(typeof(IAction).Assembly);
		}

		internal UserSettings _003COnStartup_003Eb__5_8(IServiceProvider _)
		{
			return UserSettings.LoadFromPath(PortableMode.SettingsPath);
		}
	}

	private IHost? _host;


	public static IServiceProvider Services { get; private set; }

	protected override async void OnStartup(StartupEventArgs e)
	{
		_003C_003En__0(e);
		string baseDirectory = AppContext.BaseDirectory;
		string text = Path.Combine(baseDirectory, "runtimes", "win", "lib", "net8.0", "Modules");
		if (Directory.Exists(text))
		{
			if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PSHOME")))
			{
				Environment.SetEnvironmentVariable("PSHOME", baseDirectory);
			}
			string text2 = Environment.GetEnvironmentVariable("PSModulePath") ?? "";
			if (!text2.Contains(text, StringComparison.OrdinalIgnoreCase))
			{
				Environment.SetEnvironmentVariable("PSModulePath", string.IsNullOrEmpty(text2) ? text : (text + ";" + text2));
			}
		}
		if (e.Args.Length == 1 && e.Args[0] == "--sample")
		{
			// Made-up data only: no PowerShell session, no audit log, and no actions to run.
			var sample = new Views.GraphWindow(new PowerShellHost(1, 1), SampleData.Target);
			sample.Closed += (_, _) => Shutdown();
			sample.Show();
			return;
		}
		if (CliMode.IsCliInvocation(e.Args))
		{
			try
			{
				Shutdown(await CliMode.RunAsync(e.Args));
			}
			catch (Exception cliEx)
			{
				// CLI setup runs before the global exception handlers below are wired; without this an
				// exception here would terminate the process with no diagnostic. Surface it and exit 1.
				try { Log.Fatal(cliEx, "CLI mode failed during startup"); } catch { }
				Console.Error.WriteLine("Fatal: " + cliEx.Message);
				Shutdown(1);
			}
			return;
		}
		AppDomain.CurrentDomain.UnhandledException += delegate(object _, UnhandledExceptionEventArgs ev)
		{
			Log.Fatal<bool>(ev.ExceptionObject as Exception, "AppDomain unhandled exception (terminating={Terminating})", ev.IsTerminating);
		};
		TaskScheduler.UnobservedTaskException += delegate(object? _, UnobservedTaskExceptionEventArgs ev)
		{
			Log.Error((Exception)ev.Exception, "Unobserved task exception");
			ev.SetObserved();
		};
		App app = this;
		object obj = _003C_003Ec._003C_003E9__5_2;
		if (obj == null)
		{
			DispatcherUnhandledExceptionEventHandler val = delegate(object _, DispatcherUnhandledExceptionEventArgs ev)
			{
				//IL_006b: Unknown result type (might be due to invalid IL or missing references)
				Log.Error(ev.Exception, "WPF dispatcher unhandled exception");
				MessageBox.Show($"An unexpected error occurred:\n\n{ev.Exception.Message}\n\nSee {PortableMode.LogsDirectory} for details.", "FSToolkit.Next error", (MessageBoxButton)0, (MessageBoxImage)16);
				ev.Handled = true;
			};
			_003C_003Ec._003C_003E9__5_2 = val;
			obj = (object)val;
		}
		((Application)app).DispatcherUnhandledException += (DispatcherUnhandledExceptionEventHandler)obj;
		try
		{
			Directory.CreateDirectory(PortableMode.LogsDirectory);
			string logFilePath = Path.Combine(PortableMode.LogsDirectory, "fstoolkit-.log");
			_host = Host.CreateDefaultBuilder().UseSerilog((Action<HostBuilderContext, LoggerConfiguration>)delegate(HostBuilderContext _, LoggerConfiguration cfg)
			{
				LoggerSinkConfiguration writeTo = ConsoleLoggerConfigurationExtensions.Console(cfg.MinimumLevel.Information().MinimumLevel.Override("Microsoft", (LogEventLevel)3).Enrich.FromLogContext().WriteTo, (LogEventLevel)0, "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}", (IFormatProvider)null, (LoggingLevelSwitch)null, (LogEventLevel?)null, (ConsoleTheme)null, false, (object)null).WriteTo;
				string text3 = logFilePath;
				int? num = 30;
				FileLoggerConfigurationExtensions.File(writeTo, text3, (LogEventLevel)0, "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}", (IFormatProvider)null, (long?)1073741824L, (LoggingLevelSwitch)null, false, false, (TimeSpan?)null, (RollingInterval)3, false, num, (Encoding)null, (FileLifecycleHooks)null, (TimeSpan?)null);
			}, false, false).ConfigureServices(delegate(IServiceCollection svc)
			{
				svc.AddSingleton((Func<IServiceProvider, PowerShellHost>)((IServiceProvider _) => new PowerShellHost(2, 10)));
				svc.AddSingleton((IServiceProvider _) => AuditLogger.CreateAsync(PortableMode.AuditDbPath).GetAwaiter().GetResult());
				svc.AddSingleton<ActionOrchestrator>();
				svc.AddSingleton((IServiceProvider _) => ActionRegistry.FromAssembly(typeof(IAction).Assembly));
				svc.AddSingleton((IServiceProvider _) => UserSettings.LoadFromPath(PortableMode.SettingsPath));
				svc.AddSingleton<IDialogService, WpfDialogService>();
				svc.AddSingleton<PreflightService>();
				svc.AddSingleton<TargetOverviewService>();
				svc.AddSingleton<MainViewModel>();
				svc.AddTransient<FleetViewModel>();
				svc.AddSingleton<MainWindow>();
			}).Build();
			await _host.StartAsync();
			Services = _host.Services;

			// Apply any saved DNS-suffix override so hostname resolution works at the current site.
			try
			{
				var settings = Services.GetRequiredService<UserSettings>();
				if (!string.IsNullOrWhiteSpace(settings.DnsSuffixOverride))
					FSToolkit.App.Services.PreflightService.SuffixOverride = settings.DnsSuffixOverride;
			}
			catch { }
			Log.Information<bool, string, string>("FSToolkit.Next started; portable={IsPortable}; logs={LogsDir}; audit={AuditPath}", PortableMode.IsPortable, PortableMode.LogsDirectory, PortableMode.AuditDbPath);
			MainWindow requiredService = Services.GetRequiredService<MainWindow>();
			((FrameworkElement)requiredService).DataContext = Services.GetRequiredService<MainViewModel>();
			((Window)requiredService).Show();

			// Non-blocking heads-up if not elevated: nearly every remote action needs admin, and
			// without it the user just gets a wall of "Access is denied" and assumes the tool is broken.
			try
			{
				using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
				var principal = new System.Security.Principal.WindowsPrincipal(identity);
				if (!principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
				{
					MessageBox.Show(
						"FSToolkit.Next is not running as administrator.\n\nMost actions (remote admin, services, WMI, registry) require elevation and will fail with \"Access is denied\".\n\nFor full functionality, close this and re-launch by right-clicking FSToolkit.Next.exe → Run as administrator.",
						"Not running as administrator",
						(MessageBoxButton)0, (MessageBoxImage)48);  // OK / Warning
				}
			}
			catch { /* identity check is best-effort */ }
		}
		catch (Exception ex)
		{
			Log.Fatal(ex, "FSToolkit.Next failed to start");
			MessageBox.Show($"FSToolkit.Next failed to start:\n\n{ex}\n\nCheck that PowerShell 7 can be hosted (Microsoft.PowerShell.SDK loaded) and that {PortableMode.LogsDirectory} is writable.", "Startup error", (MessageBoxButton)0, (MessageBoxImage)16);
			Shutdown(1);
		}
	}

	protected override async void OnExit(ExitEventArgs e)
	{
		if (_host != null)
		{
			try
			{
				await Services.GetRequiredService<PowerShellHost>().DisposeAsync();
				await Services.GetRequiredService<AuditLogger>().DisposeAsync();
				await _host.StopAsync();
			}
			catch
			{
			}
			_host.Dispose();
		}
		_003C_003En__1(e);
	}


	[CompilerGenerated]
	[DebuggerHidden]
	private void _003C_003En__0(StartupEventArgs e)
	{
		base.OnStartup(e);
	}

	[CompilerGenerated]
	[DebuggerHidden]
	private void _003C_003En__1(ExitEventArgs e)
	{
		base.OnExit(e);
	}
}
