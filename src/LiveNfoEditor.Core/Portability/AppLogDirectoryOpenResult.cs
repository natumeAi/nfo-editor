namespace LiveNfoEditor.Core.Portability;

public sealed class AppLogDirectoryOpenResult
{
    private AppLogDirectoryOpenResult(
        AppLogDirectoryOpenStatus status,
        AppLogFailureCode failureCode)
    {
        Status = status;
        FailureCode = failureCode;
    }

    public AppLogDirectoryOpenStatus Status { get; }

    public bool IsOpened => Status == AppLogDirectoryOpenStatus.Opened;

    public AppLogFailureCode FailureCode { get; }

    public static AppLogDirectoryOpenResult Create(
        AppLogDirectoryOpenStatus status,
        AppLogFailureCode failureCode = AppLogFailureCode.None)
    {
        if (!Enum.IsDefined(status)
            || status == AppLogDirectoryOpenStatus.None)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (!Enum.IsDefined(failureCode))
        {
            throw new ArgumentOutOfRangeException(nameof(failureCode));
        }

        bool requiresFailure = status is
            AppLogDirectoryOpenStatus.DirectoryUnavailable or
            AppLogDirectoryOpenStatus.LaunchFailed;
        if (requiresFailure != (failureCode != AppLogFailureCode.None))
        {
            throw new ArgumentException(
                "Only a directory failure can expose a failure code.",
                nameof(failureCode));
        }

        return new AppLogDirectoryOpenResult(status, failureCode);
    }
}
