namespace LiveNfoEditor.Core.Portability;

public interface ISettingsService
{
    ApplicationSettings Current { get; }

    Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken);

    Task<SettingsSaveResult> SaveAsync(
        ApplicationSettings settings,
        CancellationToken cancellationToken);
}
