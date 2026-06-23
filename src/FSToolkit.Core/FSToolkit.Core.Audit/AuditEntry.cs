using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace FSToolkit.Core.Audit;

public sealed record AuditEntry
{
	public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;


	public required string Operator { get; init; }

	public AuditSource Source { get; init; }

	public string? SessionId { get; init; }

	public required string InvocationId { get; init; }

	public required string ActionId { get; init; }

	public required string ActionName { get; init; }

	public string? TargetComputer { get; init; }

	public string? TargetUser { get; init; }

	public IReadOnlyDictionary<string, object?>? Parameters { get; init; }

	public required string Status { get; init; }

	public string? Summary { get; init; }

	public long DurationMs { get; init; }

	public bool IsSensitive { get; init; }

	public string? ErrorMessage { get; init; }

	[CompilerGenerated]
	[SetsRequiredMembers]
	private AuditEntry(AuditEntry original)
	{
		TimestampUtc = original.TimestampUtc;
		Operator = original.Operator;
		Source = original.Source;
		SessionId = original.SessionId;
		InvocationId = original.InvocationId;
		ActionId = original.ActionId;
		ActionName = original.ActionName;
		TargetComputer = original.TargetComputer;
		TargetUser = original.TargetUser;
		Parameters = original.Parameters;
		Status = original.Status;
		Summary = original.Summary;
		DurationMs = original.DurationMs;
		IsSensitive = original.IsSensitive;
		ErrorMessage = original.ErrorMessage;
	}

	public AuditEntry()
	{
	}
}
