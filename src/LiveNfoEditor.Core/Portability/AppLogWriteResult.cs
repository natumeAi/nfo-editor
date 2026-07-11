namespace LiveNfoEditor.Core.Portability;

public sealed class AppLogWriteResult
{
    private AppLogWriteResult(
        AppLogWriteStatus status,
        bool rotated,
        AppLogFailureStage failureStage,
        AppLogFailureCode failureCode,
        AppLogTemporaryDiagnosticStatus temporaryDiagnosticStatus)
    {
        Status = status;
        Rotated = rotated;
        FailureStage = failureStage;
        FailureCode = failureCode;
        TemporaryDiagnosticStatus = temporaryDiagnosticStatus;
    }

    public AppLogWriteStatus Status { get; }

    public bool Rotated { get; }

    public AppLogFailureStage FailureStage { get; }

    public AppLogFailureCode FailureCode { get; }

    public AppLogTemporaryDiagnosticStatus TemporaryDiagnosticStatus { get; }

    public static AppLogWriteResult Create(
        AppLogWriteStatus status,
        bool rotated = false,
        AppLogFailureStage failureStage = AppLogFailureStage.None,
        AppLogFailureCode failureCode = AppLogFailureCode.None,
        AppLogTemporaryDiagnosticStatus temporaryDiagnosticStatus =
            AppLogTemporaryDiagnosticStatus.NotRequired)
    {
        if (!Enum.IsDefined(status) || status == AppLogWriteStatus.None)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (!Enum.IsDefined(failureStage))
        {
            throw new ArgumentOutOfRangeException(nameof(failureStage));
        }

        if (!Enum.IsDefined(failureCode))
        {
            throw new ArgumentOutOfRangeException(nameof(failureCode));
        }

        if (!Enum.IsDefined(temporaryDiagnosticStatus)
            || temporaryDiagnosticStatus == AppLogTemporaryDiagnosticStatus.None)
        {
            throw new ArgumentOutOfRangeException(
                nameof(temporaryDiagnosticStatus));
        }

        bool isFailure = status is
            AppLogWriteStatus.Degraded or
            AppLogWriteStatus.Unavailable;
        bool hasFailureStage = failureStage != AppLogFailureStage.None;
        bool hasFailureCode = failureCode != AppLogFailureCode.None;
        if (isFailure && (!hasFailureStage || !hasFailureCode)
            || !isFailure && (hasFailureStage || hasFailureCode))
        {
            throw new ArgumentException(
                "Only degraded or unavailable writes require failure details.",
                nameof(status));
        }

        AppLogTemporaryDiagnosticStatus requiredTemporaryStatus = status switch
        {
            AppLogWriteStatus.Degraded =>
                AppLogTemporaryDiagnosticStatus.Written,
            AppLogWriteStatus.Unavailable =>
                AppLogTemporaryDiagnosticStatus.Failed,
            _ => AppLogTemporaryDiagnosticStatus.NotRequired,
        };
        if (temporaryDiagnosticStatus != requiredTemporaryStatus)
        {
            throw new ArgumentException(
                "The temporary diagnostic status contradicts the write status.",
                nameof(temporaryDiagnosticStatus));
        }

        if (rotated && status is not (
            AppLogWriteStatus.Written or
            AppLogWriteStatus.Degraded or
            AppLogWriteStatus.Unavailable))
        {
            throw new ArgumentException(
                "Only a write attempt can report completed log rotation.",
                nameof(rotated));
        }

        return new AppLogWriteResult(
            status,
            rotated,
            failureStage,
            failureCode,
            temporaryDiagnosticStatus);
    }
}
