namespace LiveNfoEditor.Core.Portability;

public sealed class SettingsLoadResult
{
    private SettingsLoadResult(
        SettingsLoadStatus status,
        ApplicationSettings settings,
        SettingsFailureCode failureCode)
    {
        Status = status;
        Settings = settings;
        FailureCode = failureCode;
    }

    public SettingsLoadStatus Status { get; }

    public ApplicationSettings Settings { get; }

    public SettingsFailureCode FailureCode { get; }

    public static SettingsLoadResult Create(
        SettingsLoadStatus status,
        ApplicationSettings settings,
        SettingsFailureCode failureCode = SettingsFailureCode.None)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(settings);
        if (!Enum.IsDefined(failureCode))
        {
            throw new ArgumentOutOfRangeException(nameof(failureCode));
        }

        bool requiresFailure = status is
            SettingsLoadStatus.InvalidDataUsingDefaults or
            SettingsLoadStatus.UnsupportedVersionUsingDefaults or
            SettingsLoadStatus.ReadFailedUsingDefaults;
        if (requiresFailure != (failureCode != SettingsFailureCode.None))
        {
            throw new ArgumentException(
                "The failure code must match the load status.",
                nameof(failureCode));
        }

        return new SettingsLoadResult(status, settings, failureCode);
    }
}
