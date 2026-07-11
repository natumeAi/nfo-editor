namespace LiveNfoEditor.App.Lifecycle;

public interface IApplicationLifecycleService
{
    Task<ApplicationStartupState> LoadAsync(
        CancellationToken cancellationToken);

    WindowPlacementCaptureResult Capture();

    Task<ApplicationLifecycleSaveResult> SaveAsync(
        string? recentConcertDirectory,
        CancellationToken cancellationToken);
}
