using System;
using System.CodeDom.Compiler;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Dynamic;
using System.Linq;
using System.Management.Automation;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using FSToolkit.App.Services;
using FSToolkit.Core;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.ViewModels;

public class MainViewModel : ObservableObject
{
	private readonly ActionRegistry _registry;

	private readonly ActionOrchestrator _orchestrator;

	private readonly IDialogService _dialogs;

	private readonly PreflightService _preflight;

	private readonly TargetOverviewService _overviewSvc;

	private readonly UserSettings _settings;

	private CancellationTokenSource? _currentRunCts;

	private string _sessionId = Guid.NewGuid().ToString("n");

	private string? _resolvedTargetFqdn;

	// When set, the next RunActionAsync uses these instead of prompting (graph-triggered actions).
	private IReadOnlyDictionary<string, object>? _externalParameters;

	public async Task RunActionFromExternalAsync(IAction action, IReadOnlyDictionary<string, object?> parameters)
	{
		var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		foreach (var kv in parameters)
			if (kv.Value != null) dict[kv.Key] = kv.Value;
		_externalParameters = dict;
		await RunActionAsync(action);
	}

	private string _targetComputer = "";

	private string _targetUser = "";

	private CategoryItem _selectedCategory = BuildCategory("Diagnostics");

	private string _searchText = "";

	private IAction? _selectedAction;

	private bool _isRunning;

	private string _statusText = "Idle";

	private string _preflightText = "";

	private bool _preflightOk;

	private string _selectedActionHelp = "";

	private string _inlineCommand = "";

	private TargetOverview? _overview;

	private bool _overviewLoading;

	private string _overviewStatus = "";

	private HistoryEntry? _lastSelectedHistoryEntry;

	private readonly List<string> _commandHistory = new List<string>();

	private int _historyPosition = -1;

	private static readonly Dictionary<string, string> CategoryIconMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["★ Favorites"] = "Star24",
		["All actions"] = "AppsList24",
		["Diagnostics"] = "Stethoscope24",
		["Session & Profiles"] = "Person24",
		["Security & Audit"] = "ShieldKeyhole24",
		["Files & Storage"] = "Folder24",
		["Software"] = "Apps24",
		["System & Network"] = "Settings24",
		["Printers"] = "Print24"
	};

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private AsyncRelayCommand<IAction?>? runActionCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand? cancelRunCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand? clearFieldsCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand<HistoryEntry?>? loadHistoryEntryCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand? clearOutputLogCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand? focusSearchCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand<IAction?>? toggleFavoriteCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private AsyncRelayCommand? refreshOverviewCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private AsyncRelayCommand? runPreflightCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private AsyncRelayCommand? runInlineCommandCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand? historyPrevCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	private RelayCommand? historyNextCommand;

	public string CurrentSessionId => _sessionId;

	public ObservableCollection<CategoryItem> Categories { get; } = new ObservableCollection<CategoryItem>();


	public ObservableCollection<IAction> VisibleActions { get; } = new ObservableCollection<IAction>();


	public ObservableCollection<ActionOutput> OutputLog { get; } = new ObservableCollection<ActionOutput>();


	public ObservableCollection<HistoryEntry> SessionHistory { get; } = new ObservableCollection<HistoryEntry>();


	public ObservableCollection<string> RecentTargets { get; } = new ObservableCollection<string>();


	public ObservableCollection<ExpandoObject> ResultRows { get; } = new ObservableCollection<ExpandoObject>();

	// DataGrid renders a DataView natively with auto-generated columns (ExpandoObject does not work
	// with AutoGenerateColumns). We mirror ResultRows into this table for display.
	private System.Data.DataView? _resultsView;
	public System.Data.DataView? ResultsView
	{
		get { return _resultsView; }
		set
		{
			if (!ReferenceEquals(_resultsView, value))
			{
				OnPropertyChanging("ResultsView");
				_resultsView = value;
				OnPropertyChanged("ResultsView");
			}
		}
	}

	// Build a DataTable from the current ResultRows and publish it as the grid's source.
	private void RefreshResultsView()
	{
		var table = new System.Data.DataTable();
		if (ResultRows.Count > 0 && ResultRows[0] is IDictionary<string, object> firstRow)
		{
			foreach (var key in firstRow.Keys)
				table.Columns.Add(key, typeof(string));
			foreach (var row in ResultRows)
			{
				if (row is IDictionary<string, object> dict)
				{
					var values = new object[table.Columns.Count];
					int i = 0;
					foreach (System.Data.DataColumn col in table.Columns)
					{
						values[i++] = (dict.TryGetValue(col.ColumnName, out var v) && v != null) ? v.ToString() : "";
					}
					table.Rows.Add(values);
				}
			}
		}
		ResultsView = table.DefaultView;
	}


	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string TargetComputer
	{
		get
		{
			return _targetComputer;
		}
		[MemberNotNull("_targetComputer")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_targetComputer, value))
			{
				OnPropertyChanging("TargetComputer");
				_targetComputer = value;
				OnTargetComputerChanged(value);
				OnPropertyChanged("TargetComputer");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string TargetUser
	{
		get
		{
			return _targetUser;
		}
		[MemberNotNull("_targetUser")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_targetUser, value))
			{
				OnPropertyChanging("TargetUser");
				_targetUser = value;
				OnPropertyChanged("TargetUser");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public CategoryItem SelectedCategory
	{
		get
		{
			return _selectedCategory;
		}
		[MemberNotNull("_selectedCategory")]
		set
		{
			if (!EqualityComparer<CategoryItem>.Default.Equals(_selectedCategory, value))
			{
				OnPropertyChanging("SelectedCategory");
				_selectedCategory = value;
				OnSelectedCategoryChanged(value);
				OnPropertyChanged("SelectedCategory");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string SearchText
	{
		get
		{
			return _searchText;
		}
		[MemberNotNull("_searchText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_searchText, value))
			{
				OnPropertyChanging("SearchText");
				_searchText = value;
				OnSearchTextChanged(value);
				OnPropertyChanged("SearchText");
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
				OnSelectedActionChanged(value);
				OnPropertyChanged("SelectedAction");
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
				OnIsRunningChanged(value);
				OnPropertyChanged("IsRunning");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string StatusText
	{
		get
		{
			return _statusText;
		}
		[MemberNotNull("_statusText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_statusText, value))
			{
				OnPropertyChanging("StatusText");
				_statusText = value;
				OnPropertyChanged("StatusText");
			}
		}
	}

	private string _currentScript = "";
	public string CurrentScript
	{
		get { return _currentScript; }
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_currentScript, value))
			{
				OnPropertyChanging("CurrentScript");
				_currentScript = value;
				OnPropertyChanged("CurrentScript");
			}
		}
	}

	// Live execution feed — the actual script output as it streams, shown in the live panel.
	public ObservableCollection<ActionOutput> LiveFeed { get; } = new ObservableCollection<ActionOutput>();

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string PreflightText
	{
		get
		{
			return _preflightText;
		}
		[MemberNotNull("_preflightText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_preflightText, value))
			{
				OnPropertyChanging("PreflightText");
				_preflightText = value;
				OnPropertyChanged("PreflightText");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public bool PreflightOk
	{
		get
		{
			return _preflightOk;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_preflightOk, value))
			{
				OnPropertyChanging("PreflightOk");
				_preflightOk = value;
				OnPropertyChanged("PreflightOk");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string SelectedActionHelp
	{
		get
		{
			return _selectedActionHelp;
		}
		[MemberNotNull("_selectedActionHelp")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_selectedActionHelp, value))
			{
				OnPropertyChanging("SelectedActionHelp");
				_selectedActionHelp = value;
				OnPropertyChanged("SelectedActionHelp");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string InlineCommand
	{
		get
		{
			return _inlineCommand;
		}
		[MemberNotNull("_inlineCommand")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_inlineCommand, value))
			{
				OnPropertyChanging("InlineCommand");
				_inlineCommand = value;
				OnInlineCommandChanged(value);
				OnPropertyChanged("InlineCommand");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public TargetOverview? Overview
	{
		get
		{
			return _overview;
		}
		set
		{
			if (!EqualityComparer<TargetOverview>.Default.Equals(_overview, value))
			{
				OnPropertyChanging("Overview");
				_overview = value;
				OnPropertyChanged("Overview");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public bool OverviewLoading
	{
		get
		{
			return _overviewLoading;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_overviewLoading, value))
			{
				OnPropertyChanging("OverviewLoading");
				_overviewLoading = value;
				OnOverviewLoadingChanged(value);
				OnPropertyChanged("OverviewLoading");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string OverviewStatus
	{
		get
		{
			return _overviewStatus;
		}
		[MemberNotNull("_overviewStatus")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_overviewStatus, value))
			{
				OnPropertyChanging("OverviewStatus");
				_overviewStatus = value;
				OnPropertyChanged("OverviewStatus");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public HistoryEntry? LastSelectedHistoryEntry
	{
		get
		{
			return _lastSelectedHistoryEntry;
		}
		set
		{
			if (!EqualityComparer<HistoryEntry>.Default.Equals(_lastSelectedHistoryEntry, value))
			{
				OnPropertyChanging("LastSelectedHistoryEntry");
				_lastSelectedHistoryEntry = value;
				OnLastSelectedHistoryEntryChanged(value);
				OnPropertyChanged("LastSelectedHistoryEntry");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<IAction?> RunActionCommand => (IAsyncRelayCommand<IAction?>)(object)(runActionCommand ?? (runActionCommand = new AsyncRelayCommand<IAction>((Func<IAction, Task>)RunActionAsync, (Predicate<IAction>)CanRunAction)));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CancelRunCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			RelayCommand obj = cancelRunCommand;
			if (obj == null)
			{
				RelayCommand val = new RelayCommand((Action)CancelRun);
				RelayCommand val2 = val;
				cancelRunCommand = val;
				obj = val2;
			}
			return (IRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ClearFieldsCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			RelayCommand obj = clearFieldsCommand;
			if (obj == null)
			{
				RelayCommand val = new RelayCommand((Action)ClearFields);
				RelayCommand val2 = val;
				clearFieldsCommand = val;
				obj = val2;
			}
			return (IRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<HistoryEntry?> LoadHistoryEntryCommand => (IRelayCommand<HistoryEntry?>)(object)(loadHistoryEntryCommand ?? (loadHistoryEntryCommand = new RelayCommand<HistoryEntry>((Action<HistoryEntry>)LoadHistoryEntry)));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ClearOutputLogCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			RelayCommand obj = clearOutputLogCommand;
			if (obj == null)
			{
				RelayCommand val = new RelayCommand((Action)ClearOutputLog);
				RelayCommand val2 = val;
				clearOutputLogCommand = val;
				obj = val2;
			}
			return (IRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand FocusSearchCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			RelayCommand obj = focusSearchCommand;
			if (obj == null)
			{
				RelayCommand val = new RelayCommand((Action)FocusSearch);
				RelayCommand val2 = val;
				focusSearchCommand = val;
				obj = val2;
			}
			return (IRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<IAction?> ToggleFavoriteCommand => (IRelayCommand<IAction?>)(object)(toggleFavoriteCommand ?? (toggleFavoriteCommand = new RelayCommand<IAction>((Action<IAction>)ToggleFavorite)));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RefreshOverviewCommand
	{
		get
		{
			//IL_0023: Unknown result type (might be due to invalid IL or missing references)
			//IL_0028: Unknown result type (might be due to invalid IL or missing references)
			//IL_002a: Expected O, but got Unknown
			//IL_002f: Expected O, but got Unknown
			AsyncRelayCommand obj = refreshOverviewCommand;
			if (obj == null)
			{
				AsyncRelayCommand val = new AsyncRelayCommand((Func<Task>)RefreshOverviewAsync, (Func<bool>)CanLoadOverview);
				AsyncRelayCommand val2 = val;
				refreshOverviewCommand = val;
				obj = val2;
			}
			return (IAsyncRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RunPreflightCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			AsyncRelayCommand obj = runPreflightCommand;
			if (obj == null)
			{
				AsyncRelayCommand val = new AsyncRelayCommand((Func<Task>)RunPreflightAsync);
				AsyncRelayCommand val2 = val;
				runPreflightCommand = val;
				obj = val2;
			}
			return (IAsyncRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RunInlineCommandCommand
	{
		get
		{
			//IL_0023: Unknown result type (might be due to invalid IL or missing references)
			//IL_0028: Unknown result type (might be due to invalid IL or missing references)
			//IL_002a: Expected O, but got Unknown
			//IL_002f: Expected O, but got Unknown
			AsyncRelayCommand obj = runInlineCommandCommand;
			if (obj == null)
			{
				AsyncRelayCommand val = new AsyncRelayCommand((Func<Task>)RunInlineCommandAsync, (Func<bool>)CanRunInlineCommand);
				AsyncRelayCommand val2 = val;
				runInlineCommandCommand = val;
				obj = val2;
			}
			return (IAsyncRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand HistoryPrevCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			RelayCommand obj = historyPrevCommand;
			if (obj == null)
			{
				RelayCommand val = new RelayCommand((Action)HistoryPrev);
				RelayCommand val2 = val;
				historyPrevCommand = val;
				obj = val2;
			}
			return (IRelayCommand)(object)obj;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand HistoryNextCommand
	{
		get
		{
			//IL_0017: Unknown result type (might be due to invalid IL or missing references)
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_001e: Expected O, but got Unknown
			//IL_0023: Expected O, but got Unknown
			RelayCommand obj = historyNextCommand;
			if (obj == null)
			{
				RelayCommand val = new RelayCommand((Action)HistoryNext);
				RelayCommand val2 = val;
				historyNextCommand = val;
				obj = val2;
			}
			return (IRelayCommand)(object)obj;
		}
	}

	public event EventHandler? FocusSearchRequested;

	private static CategoryItem BuildCategory(string name, int count = 0)
	{
		string value;
		return new CategoryItem(name, CategoryIconMap.TryGetValue(name, out value) ? value : "List24", count);
	}

	public MainViewModel(ActionRegistry registry, ActionOrchestrator orchestrator, IDialogService dialogs, PreflightService preflight, TargetOverviewService overviewSvc, UserSettings settings)
	{
		UserSettings settings2 = settings;
		_registry = registry;
		_orchestrator = orchestrator;
		_dialogs = dialogs;
		_preflight = preflight;
		_overviewSvc = overviewSvc;
		_settings = settings2;
		Categories.Add(BuildCategory("★ Favorites"));
		Categories.Add(BuildCategory("All actions", registry.All.Count()));
		foreach (string category in registry.Categories)
		{
			Categories.Add(BuildCategory(category, registry.InCategory(category).Count()));
		}
		foreach (string recentTarget in settings2.RecentTargets)
		{
			RecentTargets.Add(recentTarget);
		}
		if (!string.IsNullOrWhiteSpace(settings2.LastSelectedCategory))
		{
			CategoryItem categoryItem = Categories.FirstOrDefault((CategoryItem c) => string.Equals(c.Name, settings2.LastSelectedCategory, StringComparison.OrdinalIgnoreCase));
			if (categoryItem != null)
			{
				_selectedCategory = categoryItem;
			}
		}
		if (!string.IsNullOrWhiteSpace(settings2.LastTargetComputer))
		{
			_targetComputer = settings2.LastTargetComputer;
		}
		RefreshVisibleActions();
		BindingOperations.EnableCollectionSynchronization((IEnumerable)OutputLog, new object());
	}

	private void RefreshVisibleActions()
	{
		VisibleActions.Clear();
		IEnumerable<IAction> enumerable;
		if (!string.IsNullOrWhiteSpace(SearchText))
		{
			// Search name/description/category AND the detailed step-by-step "what this does" text.
			string q = SearchText;
			enumerable = _registry.All.Where((IAction a) =>
				a.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
				|| a.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
				|| a.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
				|| FSToolkit.App.Services.ActionStepsService.Matches(a.Id, q));
		}
		else if (SelectedCategory?.Name == "★ Favorites")
			enumerable = _registry.All.Where((IAction a) => _settings.FavoriteActionIds.Contains(a.Id));
		else if (SelectedCategory?.Name == "All actions")
			enumerable = _registry.All;
		else if (SelectedCategory != null)
			enumerable = _registry.InCategory(SelectedCategory.Name);
		else
			enumerable = Array.Empty<IAction>();
		foreach (IAction item in enumerable)
		{
			VisibleActions.Add(item);
		}
	}

	private async Task RunActionAsync(IAction? action)
	{
		if (action == null)
		{
			return;
		}
		string snapshotTarget = TargetComputer;
		string targetUser = TargetUser;
		string resolvedTargetFqdn = _resolvedTargetFqdn;
		if (action.RequiresConfirmation || action.IsSensitive)
		{
			// Skip the confirm dialog when the run was already confirmed externally (e.g. graph right-click).
			if (_externalParameters == null)
			{
				string message = (action.RequiresTarget ? $"Run '{action.DisplayName}' against {snapshotTarget}?\n\n{action.Description}" : ("Run '" + action.DisplayName + "'?\n\n" + action.Description));
				if (!_dialogs.Confirm("Confirm action", message, action.RequiresConfirmation))
				{
					return;
				}
			}
		}
		IReadOnlyDictionary<string, object> parameters;
		if (_externalParameters != null)
		{
			// Parameters supplied programmatically (graph action); don't prompt.
			parameters = _externalParameters;
			_externalParameters = null;
		}
		else if (action.Parameters.Count > 0)
		{
			IReadOnlyDictionary<string, object> readOnlyDictionary = _dialogs.PromptForParameters(action);
			if (readOnlyDictionary == null)
			{
				return;
			}
			parameters = readOnlyDictionary;
		}
		else
		{
			parameters = new Dictionary<string, object>();
		}
		if (action.RequiresTarget && !string.IsNullOrWhiteSpace(snapshotTarget))
		{
			RememberTarget(snapshotTarget);
		}
		IsRunning = true;
		StatusText = "Running " + action.DisplayName + "...";
		CurrentScript = action.DisplayName + "  →  " + ((snapshotTarget.Length > 0) ? snapshotTarget : "(local)");
		LiveFeed.Clear();
		OutputLog.Add(new ActionOutput(DateTimeOffset.Now, (ActionOutputKind)0, $"─── {action.Id}  →  {((snapshotTarget.Length > 0) ? snapshotTarget : "(no target)")} ───"));
		_currentRunCts = new CancellationTokenSource();
		Progress<ActionOutput> progress = new Progress<ActionOutput>(delegate(ActionOutput msg)
		{
			OutputLog.Add(msg);
			while (OutputLog.Count > 2000)
			{
				OutputLog.RemoveAt(0);
			}
			// Live feed: same stream, but cleared per-run so it shows ONLY the current execution.
			LiveFeed.Add(msg);
			while (LiveFeed.Count > 500)
			{
				LiveFeed.RemoveAt(0);
			}
		});
		try
		{
			// Use the name the operator actually typed. Letting WinRM/CIM resolve it themselves is
			// safer than substituting a preflight-resolved FQDN, which can be a DNS wildcard match
			// (e.g. "ws-1234" wrongly resolving to "2.corp.example"). Only fall back to the resolved
			// FQDN if the typed name is somehow blank.
			string targetComputer = (action.RequiresTarget ? (string.IsNullOrWhiteSpace(snapshotTarget) ? resolvedTargetFqdn : snapshotTarget) : null);
			ActionOrchestrator orchestrator = _orchestrator;
			InvocationRequest val = new InvocationRequest();
			val.Operator = (Environment.UserName);
			val.SessionId = (_sessionId);
			val.TargetComputer = (targetComputer);
			val.TargetUser = (string.IsNullOrWhiteSpace(targetUser) ? null : targetUser);
			val.Parameters = (parameters);
			ActionResult val2 = await orchestrator.ExecuteAsync(action, val, (IProgress<ActionOutput>)progress, _currentRunCts.Token);
			PopulateResultRows(val2.Data);
			List<ExpandoObject> savedRows = ResultRows.ToList();
			ObservableCollection<HistoryEntry> sessionHistory = SessionHistory;
			HistoryEntry obj = new HistoryEntry
			{
				Timestamp = DateTime.Now,
				ActionName = action.DisplayName,
				Target = snapshotTarget
			};
			ActionResultStatus status = val2.Status;
			obj.Status = status.ToString();
			obj.Summary = val2.Summary;
			obj.DurationMs = (int)val2.Duration.TotalMilliseconds;
			obj.SavedRows = savedRows;
			sessionHistory.Insert(0, obj);
			while (SessionHistory.Count > 50)
			{
				SessionHistory.RemoveAt(SessionHistory.Count - 1);
			}
			StatusText = $"{val2.Status}: {val2.Summary} ({val2.Duration.TotalMilliseconds:F0} ms)";
		}
		finally
		{
			IsRunning = false;
			CurrentScript = "";
			_currentRunCts?.Dispose();
			_currentRunCts = null;
		}
	}

	private void PopulateResultRows(IReadOnlyList<object>? data)
	{
		ResultRows.Clear();
		if (data == null)
		{
			RefreshResultsView();
			return;
		}
		foreach (object datum in data)
		{
			if (datum == null) continue;
			IDictionary<string, object> dictionary = new ExpandoObject();

			// Case 1: PowerShell PSObject — enumerate its Properties.
			if (datum is PSObject pso)
			{
				foreach (PSPropertyInfo property in pso.Properties)
				{
					try { dictionary[property.Name] = property.Value?.ToString() ?? ""; }
					catch { dictionary[property.Name] = ""; }
				}
				// If the PSObject wrapped a primitive (string/int), Properties may be empty —
				// fall back to the underlying base object.
				if (dictionary.Count == 0 && pso.BaseObject != null)
				{
					ExtractClrProperties(pso.BaseObject, dictionary);
				}
			}
			// Case 2: already a dictionary (hashtable / IDictionary).
			else if (datum is IDictionary rawDict)
			{
				foreach (DictionaryEntry de in rawDict)
					dictionary[de.Key?.ToString() ?? ""] = de.Value?.ToString() ?? "";
			}
			// Case 3: plain CLR object — reflect its properties.
			else
			{
				ExtractClrProperties(datum, dictionary);
			}

			// Last resort: single-value row.
			if (dictionary.Count == 0)
				dictionary["Value"] = datum.ToString() ?? "";

			ResultRows.Add((ExpandoObject)dictionary);
		}
		RefreshResultsView();
	}

	private static void ExtractClrProperties(object datum, IDictionary<string, object> dictionary)
	{
		// Skip reflection for primitives/strings — they have no meaningful columns.
		var t = datum.GetType();
		if (t.IsPrimitive || datum is string || datum is decimal || datum is DateTime)
			return;
		foreach (PropertyInfo pi in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (pi.GetIndexParameters().Length > 0) continue; // skip indexers
			try { dictionary[pi.Name] = pi.GetValue(datum)?.ToString() ?? ""; }
			catch { dictionary[pi.Name] = ""; }
		}
	}

	private bool CanRunAction(IAction? action)
	{
		if (!IsRunning && action != null)
		{
			if (action.RequiresTarget)
			{
				return !string.IsNullOrWhiteSpace(TargetComputer);
			}
			return true;
		}
		return false;
	}

	private void CancelRun()
	{
		_currentRunCts?.Cancel();
		StatusText = "Cancelling...";
	}

	private void ClearFields()
	{
		TargetComputer = "";
		TargetUser = "";
		OutputLog.Clear();
		ResultRows.Clear();
		StatusText = "Idle";
		PreflightText = "";
		PreflightOk = false;
		_resolvedTargetFqdn = null;
	}

	private void LoadHistoryEntry(HistoryEntry? entry)
	{
		if (entry == null)
		{
			return;
		}
		ResultRows.Clear();
		foreach (ExpandoObject savedRow in entry.SavedRows)
		{
			ResultRows.Add(savedRow);
		}
		RefreshResultsView();
		StatusText = $"Showing {entry.ActionName} from {entry.Timestamp:HH:mm:ss} ({entry.SavedRows.Count} rows)";
	}

	private void ClearOutputLog()
	{
		OutputLog.Clear();
		ResultRows.Clear();
	}

	private void FocusSearch()
	{
		this.FocusSearchRequested?.Invoke(this, EventArgs.Empty);
	}

	private void ToggleFavorite(IAction? action)
	{
		if (action != null)
		{
			_settings.ToggleFavorite(action.Id);
			_settings.Save();
			RefreshVisibleActions();
		}
	}

	private async Task RefreshOverviewAsync()
	{
		if (string.IsNullOrWhiteSpace(TargetComputer))
		{
			return;
		}
		OverviewLoading = true;
		OverviewStatus = "Loading — pooled PSSession running system / network / GPO / sessions...";
		string lastWarning = "";
		Progress<ActionOutput> progress = new Progress<ActionOutput>(delegate(ActionOutput msg)
		{
			if (msg.Kind == ActionOutputKind.Warning || msg.Kind == ActionOutputKind.Error)
				lastWarning = msg.Text;
		});
		try
		{
			TargetOverview targetOverview2 = (Overview = await _overviewSvc.LoadAsync(TargetComputer, progress, CancellationToken.None));
			bool anyData = targetOverview2.System != null || targetOverview2.Network != null || targetOverview2.Gpo != null || targetOverview2.Sessions != null;
			if (!anyData && !string.IsNullOrEmpty(lastWarning))
				OverviewStatus = "No data — " + lastWarning;
			else
				OverviewStatus = $"Last refreshed {targetOverview2.LoadedAt:HH:mm:ss}";
		}
		catch (Exception ex)
		{
			OverviewStatus = "Failed: " + ex.Message;
		}
		finally
		{
			OverviewLoading = false;
		}
	}

	private bool CanLoadOverview()
	{
		if (!OverviewLoading)
		{
			return !string.IsNullOrWhiteSpace(TargetComputer);
		}
		return false;
	}

	// Bumped each time a preflight starts; a slow/stale preflight checks this before writing its result
	// so rapid target edits can't let an older check overwrite a newer one.
	private int _preflightGeneration;

	private async Task RunPreflightAsync()
	{
		if (string.IsNullOrWhiteSpace(TargetComputer))
		{
			return;
		}
		int gen = ++_preflightGeneration;
		PreflightText = "Checking...";
		try
		{
			PreflightResult preflightResult = await _preflight.CheckAsync(TargetComputer, CancellationToken.None);
			if (gen != _preflightGeneration) return;
			PreflightText = preflightResult.Summary;
			PreflightOk = preflightResult.RemoteAdminReady;
			_resolvedTargetFqdn = ((preflightResult.AnyReachable && !string.IsNullOrWhiteSpace(preflightResult.ResolvedAs)) ? preflightResult.ResolvedAs : null);
		}
		catch (Exception ex)
		{
			if (gen != _preflightGeneration) return;
			PreflightText = "Check failed: " + ex.Message;
			PreflightOk = false;
			_resolvedTargetFqdn = null;
		}
	}

	/// <summary>
	/// Commit the typed target, run preflight, and (if reachable) load the overview — the
	/// "hit Enter and the details populate" path. Safe to call repeatedly.
	/// </summary>
	public async Task LoadTargetAsync()
	{
		if (string.IsNullOrWhiteSpace(TargetComputer)) return;
		RememberTarget(TargetComputer);
		await RunPreflightAsync();
		// Only pull the overview if the box is actually reachable; otherwise the cards would just
		// show errors. Preflight has already set a helpful status line either way.
		if (PreflightOk || _resolvedTargetFqdn != null)
			await RefreshOverviewAsync();
	}

	private void RememberTarget(string computer)
	{
		_settings.RememberTarget(computer);
		_settings.Save();
		string targetComputer = TargetComputer;
		RecentTargets.Clear();
		foreach (string recentTarget in _settings.RecentTargets)
		{
			RecentTargets.Add(recentTarget);
		}
		TargetComputer = targetComputer;
	}

	public bool IsFavorite(string actionId)
	{
		return _settings.FavoriteActionIds.Contains(actionId);
	}

	private async Task RunInlineCommandAsync()
	{
		if (string.IsNullOrWhiteSpace(InlineCommand))
		{
			return;
		}
		if (_commandHistory.Count != 0)
		{
			List<string> commandHistory = _commandHistory;
			if (string.Equals(commandHistory[commandHistory.Count - 1], InlineCommand, StringComparison.Ordinal))
			{
				goto IL_0080;
			}
		}
		_commandHistory.Add(InlineCommand);
		if (_commandHistory.Count > 50)
		{
			_commandHistory.RemoveAt(0);
		}
		goto IL_0080;
		IL_0080:
		_historyPosition = -1;
		IsRunning = true;
		StatusText = "Running ad-hoc command...";
		OutputLog.Add(new ActionOutput(DateTimeOffset.Now, (ActionOutputKind)0, "─── ad-hoc: " + ((InlineCommand.Length > 60) ? (InlineCommand.Substring(0, 60) + "...") : InlineCommand) + " ───"));
		_currentRunCts = new CancellationTokenSource();
		Progress<ActionOutput> progress = new Progress<ActionOutput>(delegate(ActionOutput msg)
		{
			OutputLog.Add(msg);
			while (OutputLog.Count > 2000)
			{
				OutputLog.RemoveAt(0);
			}
		});
		AdHocShellAction instance = AdHocShellAction.Instance;
		try
		{
			string targetComputer = (string.IsNullOrWhiteSpace(TargetComputer) ? null : (_resolvedTargetFqdn ?? TargetComputer));
			ActionOrchestrator orchestrator = _orchestrator;
			InvocationRequest val = new InvocationRequest();
			val.Operator = (Environment.UserName);
			val.SessionId = (_sessionId);
			val.TargetComputer = (targetComputer);
			val.Parameters = ((IReadOnlyDictionary<string, object>)new Dictionary<string, object> { ["Command"] = InlineCommand });
			ActionResult val2 = await orchestrator.ExecuteAsync((IAction)(object)instance, val, (IProgress<ActionOutput>)progress, _currentRunCts.Token);
			PopulateResultRows(val2.Data);
			List<ExpandoObject> savedRows = ResultRows.ToList();
			ObservableCollection<HistoryEntry> sessionHistory = SessionHistory;
			HistoryEntry obj = new HistoryEntry
			{
				Timestamp = DateTime.Now,
				ActionName = "Ad-hoc: " + ((InlineCommand.Length > 40) ? (InlineCommand.Substring(0, 40) + "...") : InlineCommand),
				Target = TargetComputer
			};
			ActionResultStatus status = val2.Status;
			obj.Status = status.ToString();
			obj.Summary = val2.Summary;
			obj.DurationMs = (int)val2.Duration.TotalMilliseconds;
			obj.SavedRows = savedRows;
			sessionHistory.Insert(0, obj);
			while (SessionHistory.Count > 50)
			{
				SessionHistory.RemoveAt(SessionHistory.Count - 1);
			}
			StatusText = $"{val2.Status}: {val2.Summary} ({val2.Duration.TotalMilliseconds:F0} ms)";
		}
		finally
		{
			IsRunning = false;
			_currentRunCts?.Dispose();
			_currentRunCts = null;
		}
	}

	private bool CanRunInlineCommand()
	{
		if (!IsRunning)
		{
			return !string.IsNullOrWhiteSpace(InlineCommand);
		}
		return false;
	}

	private void HistoryPrev()
	{
		if (_commandHistory.Count != 0)
		{
			if (_historyPosition == -1)
			{
				_historyPosition = _commandHistory.Count;
			}
			_historyPosition = Math.Max(0, _historyPosition - 1);
			InlineCommand = _commandHistory[_historyPosition];
		}
	}

	private void HistoryNext()
	{
		if (_commandHistory.Count != 0 && _historyPosition != -1)
		{
			_historyPosition++;
			if (_historyPosition >= _commandHistory.Count)
			{
				_historyPosition = -1;
				InlineCommand = "";
			}
			else
			{
				InlineCommand = _commandHistory[_historyPosition];
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnTargetComputerChanged(string value)
	{
		_sessionId = Guid.NewGuid().ToString("n");
		_settings.LastTargetComputer = (string.IsNullOrWhiteSpace(value) ? null : value);
		_settings.Save();
		Overview = null;
		OverviewStatus = "";
		_resolvedTargetFqdn = null;
		((IRelayCommand)RunActionCommand).NotifyCanExecuteChanged();
		((IRelayCommand)RefreshOverviewCommand).NotifyCanExecuteChanged();
		PreflightText = "";
		PreflightOk = false;
		if (_settings.AutoPreflightOnTargetChange && !string.IsNullOrWhiteSpace(value))
		{
			RunPreflightAsync();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnSelectedCategoryChanged(CategoryItem value)
	{
		RefreshVisibleActions();
		if (value != null)
		{
			_settings.LastSelectedCategory = value.Name;
			_settings.Save();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnSearchTextChanged(string value)
	{
		RefreshVisibleActions();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnSelectedActionChanged(IAction? value)
	{
		((IRelayCommand)RunActionCommand).NotifyCanExecuteChanged();
		SelectedActionHelp = ((value != null) ? ActionHelp.TryLoad(value) : "");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnIsRunningChanged(bool value)
	{
		((IRelayCommand)RunActionCommand).NotifyCanExecuteChanged();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnInlineCommandChanged(string value)
	{
		((IRelayCommand)RunInlineCommandCommand).NotifyCanExecuteChanged();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnOverviewLoadingChanged(bool value)
	{
		((IRelayCommand)RefreshOverviewCommand).NotifyCanExecuteChanged();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	private void OnLastSelectedHistoryEntryChanged(HistoryEntry? value)
	{
		if (value != null)
		{
			LoadHistoryEntryCommand.Execute(value);
		}
	}
}
