using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FSToolkit.Core.Actions;

public interface IAction
{
	string Id { get; }

	string DisplayName { get; }

	string Description { get; }

	string Category { get; }

	bool RequiresConfirmation { get; }

	bool RequiresTarget { get; }

	bool IsSensitive { get; }

	IReadOnlyList<ActionParameter> Parameters { get; }

	Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken ct);
}
