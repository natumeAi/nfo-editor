namespace LiveNfoEditor.App.ViewModels;

public sealed record UserIssueViewModel(
    string Message,
    bool IsError,
    string TargetName)
{
    public bool HasTarget => !string.IsNullOrWhiteSpace(TargetName);
}
