using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using FSToolkit.App.Services;
using FSToolkit.App.ViewModels;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.Views;

public partial class FleetWindow : Window
{
	private readonly FleetViewModel _vm;

	private readonly IDialogService _dialogs;

	private CancellationTokenSource? _cts;




	public FleetWindow(FleetViewModel vm, ActionRegistry registry, IDialogService dialogs)
	{
		InitializeComponent();
		_vm = vm;
		_dialogs = dialogs;
		DataContext = vm;
		((ItemsControl)ActionCombo).ItemsSource = (from a in registry.All
			orderby a.Category, a.DisplayName
			select a).ToList();
	}

	private void OnTargetTextChanged(object sender, TextChangedEventArgs e)
	{
		_vm.TargetInput = TargetInputBox.Text;
		_vm.RefreshTargets();
	}

	private async void OnRun(object sender, RoutedEventArgs e)
	{
		if (_vm.SelectedAction == null)
		{
			_dialogs.ShowInfo("No action selected", "Pick an action from the dropdown first.");
			return;
		}
		if (_vm.Targets.Count == 0)
		{
			_dialogs.ShowInfo("No targets", "Add at least one workstation name.");
			return;
		}
		IAction selectedAction = _vm.SelectedAction;
		IReadOnlyDictionary<string, object> parameters = new Dictionary<string, object>();
		if (selectedAction.Parameters.Count > 0)
		{
			IReadOnlyDictionary<string, object> readOnlyDictionary = _dialogs.PromptForParameters(selectedAction);
			if (readOnlyDictionary == null)
			{
				return;
			}
			parameters = readOnlyDictionary;
		}
		if (selectedAction.RequiresConfirmation && !_dialogs.Confirm("Confirm fleet action", $"About to run '{selectedAction.DisplayName}' against {_vm.Targets.Count} workstations.\n\n{selectedAction.Description}\n\nProceed?", destructive: true))
		{
			return;
		}
		_cts = new CancellationTokenSource();
		try
		{
			await _vm.RunAgainstAllAsync(parameters, Environment.UserName, _cts.Token);
		}
		finally
		{
			_cts.Dispose();
			_cts = null;
		}
	}

	private void OnClose(object sender, RoutedEventArgs e)
	{
		_cts?.Cancel();
		Close();
	}

}
