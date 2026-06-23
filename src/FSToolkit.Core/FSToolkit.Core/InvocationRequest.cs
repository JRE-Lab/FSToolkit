using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using FSToolkit.Core.Audit;

namespace FSToolkit.Core;

public sealed record InvocationRequest
{
	public string Operator { get; set; }

	public AuditSource Source { get; set; }

	public string? SessionId { get; set; }

	public string? TargetComputer { get; set; }

	public string? TargetUser { get; set; }

	public IReadOnlyDictionary<string, object?> Parameters { get; set; }

	[CompilerGenerated]
	[SetsRequiredMembers]
	private InvocationRequest(InvocationRequest original)
	{
		Operator = original.Operator;
		Source = original.Source;
		SessionId = original.SessionId;
		TargetComputer = original.TargetComputer;
		TargetUser = original.TargetUser;
		Parameters = original.Parameters;
	}

	public InvocationRequest()
	{
	}
}
