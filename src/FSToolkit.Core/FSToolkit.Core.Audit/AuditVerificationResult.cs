namespace FSToolkit.Core.Audit;

public sealed record AuditVerificationResult(bool Valid, long RowsChecked, string? Reason);
