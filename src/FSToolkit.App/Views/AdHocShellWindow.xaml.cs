using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using FSToolkit.App.Services;
using FSToolkit.Core;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.Views;

public partial class AdHocShellWindow : Window
{
	private static readonly AdHocShellAction _action = AdHocShellAction.Instance;

	private readonly ActionOrchestrator _orchestrator;

	private readonly string _target;

	private CancellationTokenSource? _cts;






	public AdHocShellWindow(ActionOrchestrator orchestrator, string target)
	{
		InitializeComponent();
		_orchestrator = orchestrator;
		_target = target;
		TargetLabel.Text = (string.IsNullOrWhiteSpace(target) ? "(no target — commands run locally)" : ("Target: " + target));
	}

	private async void OnRun(object sender, RoutedEventArgs e)
	{
		OutputBlock.Text = "";
		// Dispose the prior run's token source before replacing it, so repeated runs don't leak
		// CancellationTokenSources and Cancel always targets the current run.
		_cts?.Dispose();
		_cts = new CancellationTokenSource();
		Progress<ActionOutput> progress = new Progress<ActionOutput>(delegate(ActionOutput o)
		{
			//IL_0024: Unknown result type (might be due to invalid IL or missing references)
			TextBlock outputBlock5 = OutputBlock;
			outputBlock5.Text += $"[{o.Kind}] {o.Text}\n";
			OutputScroller.ScrollToBottom();
		});
		InvocationRequest val = new InvocationRequest();
		val.Operator = (Environment.UserName);
		val.TargetComputer = (string.IsNullOrWhiteSpace(_target) ? null : _target);
		val.Parameters = ((IReadOnlyDictionary<string, object>)new Dictionary<string, object> { ["Command"] = CommandBox.Text });
		InvocationRequest val2 = val;
		try
		{
			ActionResult val3 = await _orchestrator.ExecuteAsync((IAction)(object)_action, val2, (IProgress<ActionOutput>)progress, _cts.Token);
			if (val3.Data != null)
			{
				foreach (object datum in val3.Data)
				{
					TextBlock outputBlock = OutputBlock;
					outputBlock.Text += $"→ {datum}\n";
				}
			}
			TextBlock outputBlock2 = OutputBlock;
			outputBlock2.Text += $"\n--- {val3.Status}: {val3.Summary} ({val3.Duration.TotalMilliseconds:F0} ms) ---\n";
		}
		catch (OperationCanceledException)
		{
			TextBlock outputBlock3 = OutputBlock;
			outputBlock3.Text += "\n--- Cancelled ---\n";
		}
		catch (Exception ex2)
		{
			TextBlock outputBlock4 = OutputBlock;
			outputBlock4.Text = outputBlock4.Text + "\n[FAIL] " + ex2.Message + "\n";
		}
		finally
		{
			OutputScroller.ScrollToBottom();
		}
	}

	private void OnCancelRun(object sender, RoutedEventArgs e)
	{
		_cts?.Cancel();
	}

	private void OnClose(object sender, RoutedEventArgs e)
	{
		_cts?.Cancel();
		Close();
	}

}
