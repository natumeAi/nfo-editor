namespace LiveNfoEditor.Core.Models;

public sealed record ValidationIssue(
    ValidationIssueCode Code,
    ValidationIssueSeverity Severity,
    string? TargetFileName = null,
    int? TargetDayNumber = null);
