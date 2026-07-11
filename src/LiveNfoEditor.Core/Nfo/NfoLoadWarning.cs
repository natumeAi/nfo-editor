namespace LiveNfoEditor.Core.Nfo;

public sealed record NfoLoadWarning(
    NfoLoadWarningCode Code,
    string ElementName,
    int? OccurrenceCount = null);
