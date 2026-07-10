namespace LiveNfoEditor.Core.Portability;

public sealed class AppLogFieldValue
{
    private AppLogFieldValue(
        AppLogFieldValueKind kind,
        AppLogOperationCode? operationCode = null,
        AppLogFailureCode? failureCode = null,
        AppLogStorageMode? storageMode = null,
        RedactedLogPath? redactedPath = null)
    {
        Kind = kind;
        OperationCode = operationCode;
        FailureCode = failureCode;
        StorageMode = storageMode;
        RedactedPath = redactedPath;
    }

    public AppLogFieldValueKind Kind { get; }

    public AppLogOperationCode? OperationCode { get; }

    public AppLogFailureCode? FailureCode { get; }

    public AppLogStorageMode? StorageMode { get; }

    public RedactedLogPath? RedactedPath { get; }

    public static AppLogFieldValue FromOperation(
        AppLogOperationCode operationCode)
    {
        if (!Enum.IsDefined(operationCode)
            || operationCode == AppLogOperationCode.None)
        {
            throw new ArgumentOutOfRangeException(nameof(operationCode));
        }

        return new AppLogFieldValue(
            AppLogFieldValueKind.OperationCode,
            operationCode: operationCode);
    }

    public static AppLogFieldValue FromFailure(AppLogFailureCode failureCode)
    {
        if (!Enum.IsDefined(failureCode)
            || failureCode == AppLogFailureCode.None)
        {
            throw new ArgumentOutOfRangeException(nameof(failureCode));
        }

        return new AppLogFieldValue(
            AppLogFieldValueKind.FailureCode,
            failureCode: failureCode);
    }

    public static AppLogFieldValue FromStorage(AppLogStorageMode storageMode)
    {
        if (!Enum.IsDefined(storageMode)
            || storageMode == AppLogStorageMode.None)
        {
            throw new ArgumentOutOfRangeException(nameof(storageMode));
        }

        return new AppLogFieldValue(
            AppLogFieldValueKind.StorageMode,
            storageMode: storageMode);
    }

    public static AppLogFieldValue FromRedactedPath(
        RedactedLogPath redactedPath)
    {
        ArgumentNullException.ThrowIfNull(redactedPath);
        return new AppLogFieldValue(
            AppLogFieldValueKind.RedactedPath,
            redactedPath: redactedPath);
    }
}
