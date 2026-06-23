using System.Collections.Generic;
using System.Windows;
using FSToolkit.App.Views;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.Services;

public sealed class WpfDialogService : IDialogService
{
	public IReadOnlyDictionary<string, object?>? PromptForParameters(IAction action)
	{
		ParameterPromptDialog parameterPromptDialog = new ParameterPromptDialog(action);
		((Window)parameterPromptDialog).Owner = Application.Current.MainWindow;
		ParameterPromptDialog parameterPromptDialog2 = parameterPromptDialog;
		if (!((Window)parameterPromptDialog2).ShowDialog().GetValueOrDefault())
		{
			return null;
		}
		return parameterPromptDialog2.Values;
	}

	public bool Confirm(string title, string message, bool destructive)
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Invalid comparison between Unknown and I4
		return (int)MessageBox.Show(message, title, (MessageBoxButton)1, (MessageBoxImage)(destructive ? 48 : 32), (MessageBoxResult)((!destructive) ? 1 : 2)) == 1;
	}

	public void ShowInfo(string title, string message)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		MessageBox.Show(message, title, (MessageBoxButton)0, (MessageBoxImage)64);
	}

	public void ShowError(string title, string message)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		MessageBox.Show(message, title, (MessageBoxButton)0, (MessageBoxImage)16);
	}
}
