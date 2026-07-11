using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using FSToolkit.App.Services;
using FSToolkit.Core;
using FSToolkit.Core.Actions;
using FSToolkit.Core.Audit;

namespace FSToolkit.App.ViewModels;

public class FleetViewModel : ObservableObject
{
	private readonly ActionOrchestrator _orchestrator;

	private string _targetInput = "";

	private string _summaryLine = "";

	private bool _isRunning;

	private IAction? _selectedAction;

	public ObservableCollection<FleetTarget> Targets { get; } = new ObservableCollection<FleetTarget>();


	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string TargetInput
	{
		get
		{
			return _targetInput;
		}
		[MemberNotNull("_targetInput")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_targetInput, value))
			{
				OnPropertyChanging("TargetInput");
				_targetInput = value;
				OnPropertyChanged("TargetInput");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string SummaryLine
	{
		get
		{
			return _summaryLine;
		}
		[MemberNotNull("_summaryLine")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_summaryLine, value))
			{
				OnPropertyChanging("SummaryLine");
				_summaryLine = value;
				OnPropertyChanged("SummaryLine");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsRunning
	{
		get
		{
			return _isRunning;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isRunning, value))
			{
				OnPropertyChanging("IsRunning");
				_isRunning = value;
				OnPropertyChanged("IsRunning");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IAction? SelectedAction
	{
		get
		{
			return _selectedAction;
		}
		set
		{
			if (!EqualityComparer<IAction>.Default.Equals(_selectedAction, value))
			{
				OnPropertyChanging("SelectedAction");
				_selectedAction = value;
				OnPropertyChanged("SelectedAction");
			}
		}
	}

	public FleetViewModel(ActionOrchestrator orchestrator)
	{
		_orchestrator = orchestrator;
	}

	public void RefreshTargets()
	{
		ParseResult parseResult = TargetListParser.Parse(TargetInput);
		Targets.Clear();
		foreach (string item in parseResult.Valid)
		{
			Targets.Add(new FleetTarget
			{
				Name = item
			});
		}
		SummaryLine = (parseResult.HasInvalid ? $"{parseResult.Valid.Count} valid, {parseResult.Invalid.Count} rejected: {string.Join(", ", parseResult.Invalid)}" : $"{parseResult.Valid.Count} targets queued");
	}

	public async Task RunAgainstAllAsync(IReadOnlyDictionary<string, object?> parameters, string operatorName, CancellationToken ct)
	{
		string operatorName2 = operatorName;
		IReadOnlyDictionary<string, object?> parameters2 = parameters;
		if (SelectedAction == null || Targets.Count == 0)
		{
			return;
		}
		IsRunning = true;
		using SemaphoreSlim sem = new SemaphoreSlim(6);
		string fleetSessionId = Guid.NewGuid().ToString("n");
		await Task.WhenAll(((IEnumerable<FleetTarget>)Targets).Select((Func<FleetTarget, Task>)async delegate(FleetTarget target)
		{
			bool acquired = false;
			try
			{
				await sem.WaitAsync(ct);
				acquired = true;
				target.Status = FleetStatus.Running;
				Progress<ActionOutput> progress = new Progress<ActionOutput>(delegate(ActionOutput o)
				{
					target.LastLine = o.Text;
				});
				ActionOrchestrator orchestrator = _orchestrator;
				IAction? selectedAction = SelectedAction;
				InvocationRequest val = new InvocationRequest();
				val.Operator = (operatorName2);
				val.Source = ((AuditSource)2);
				val.SessionId = (fleetSessionId);
				val.TargetComputer = (target.Name);
				val.Parameters = (parameters2);
				ActionResult val2 = await orchestrator.ExecuteAsync(selectedAction, val, (IProgress<ActionOutput>)progress, ct);
				target.Status = (((int)val2.Status == 0) ? FleetStatus.Success : FleetStatus.Failed);
				target.Summary = val2.Summary;
				target.DurationMs = (int)val2.Duration.TotalMilliseconds;
			}
			catch (OperationCanceledException)
			{
				target.Status = FleetStatus.Cancelled;
			}
			catch (Exception ex2)
			{
				target.Status = FleetStatus.Failed;
				target.Summary = ex2.Message;
			}
			finally
			{
				if (acquired) { sem.Release(); }
			}
		}));
		IsRunning = false;
		int value = Targets.Count((FleetTarget t) => t.Status == FleetStatus.Success);
		int value2 = Targets.Count((FleetTarget t) => t.Status == FleetStatus.Failed);
		SummaryLine = $"{value} succeeded, {value2} failed, out of {Targets.Count}";
	}
}
