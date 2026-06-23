using System.Collections.Generic;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.Services;

public interface IDialogService
{
	IReadOnlyDictionary<string, object?>? PromptForParameters(IAction action);

	bool Confirm(string title, string message, bool destructive);

	void ShowInfo(string title, string message);

	void ShowError(string title, string message);
}
