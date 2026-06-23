using System;
using System.Collections.Generic;

namespace FSToolkit.Core.Actions;

public sealed record ActionResult(ActionResultStatus Status, string Summary, TimeSpan Duration, IReadOnlyList<object>? Data = null, Exception? Error = null)
{
	public static ActionResult Success(string summary, TimeSpan duration, IReadOnlyList<object>? data = null)
	{
		return new ActionResult(ActionResultStatus.Success, summary, duration, data);
	}

	public static ActionResult Failure(string summary, TimeSpan duration, Exception? error = null)
	{
		return new ActionResult(ActionResultStatus.Failure, summary, duration, null, error);
	}

	public static ActionResult Cancelled(TimeSpan duration)
	{
		return new ActionResult(ActionResultStatus.Cancelled, "Cancelled by operator", duration);
	}
}
