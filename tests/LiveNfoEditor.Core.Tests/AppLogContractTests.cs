using System.Collections.ObjectModel;
using System.Reflection;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Core.Tests;

public sealed class AppLogContractTests
{
    public enum InvalidEntryFieldsCase
    {
        MissingRequired,
        Disallowed,
        Duplicate,
        WrongValueKind,
        NullField,
    }

    public enum FieldValueFactoryCase
    {
        Operation,
        Failure,
        Storage,
        RedactedPath,
    }

    public enum AppLogWriteOutcomeCase
    {
        Written,
        Degraded,
        Unavailable,
    }

    public enum InvalidWriteResultCase
    {
        WrittenWithFailure,
        WrittenWithFailureStageOnly,
        WrittenWithFailureCodeOnly,
        DegradedWithoutFailure,
        UnavailableWithWrittenDiagnostic,
        ClosedAfterRotation,
    }

    [Theory]
    [InlineData(AppLogEventId.ApplicationStarted, AppLogLevel.Information)]
    [InlineData(AppLogEventId.ApplicationStopped, AppLogLevel.Information)]
    [InlineData(AppLogEventId.PortableStorageUnavailable, AppLogLevel.Warning)]
    [InlineData(AppLogEventId.LogRotationFailed, AppLogLevel.Error)]
    [InlineData(AppLogEventId.LogDirectoryOpenFailed, AppLogLevel.Warning)]
    [InlineData(AppLogEventId.SettingsLoadRecovered, AppLogLevel.Warning)]
    [InlineData(AppLogEventId.SettingsPersistenceFailed, AppLogLevel.Warning)]
    [InlineData(AppLogEventId.OperationFailed, AppLogLevel.Error)]
    public void CreateAcceptsOnlyTheDefinedSchema(
        AppLogEventId eventId,
        AppLogLevel level)
    {
        AppLogEntry entry = AppLogEntry.Create(
            eventId,
            level,
            CreateValidFields(eventId));

        Assert.Equal(eventId, entry.EventId);
        Assert.Equal(level, entry.Level);
    }

    [Theory]
    [InlineData(AppLogEventId.None)]
    [InlineData((AppLogEventId)999)]
    public void CreateRejectsUnknownEvent(AppLogEventId eventId)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => AppLogEntry.Create(eventId, AppLogLevel.Information));
    }

    [Theory]
    [InlineData(AppLogLevel.None)]
    [InlineData((AppLogLevel)999)]
    public void CreateRejectsUnknownLevel(AppLogLevel level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => AppLogEntry.Create(
                AppLogEventId.ApplicationStarted,
                level));
    }

    [Fact]
    public void CreateRejectsLevelNotAllowedByEvent()
    {
        Assert.Throws<ArgumentException>(
            () => AppLogEntry.Create(
                AppLogEventId.LogRotationFailed,
                AppLogLevel.Warning,
                CreateValidFields(AppLogEventId.LogRotationFailed)));
    }

    [Theory]
    [InlineData(InvalidEntryFieldsCase.MissingRequired)]
    [InlineData(InvalidEntryFieldsCase.Disallowed)]
    [InlineData(InvalidEntryFieldsCase.Duplicate)]
    [InlineData(InvalidEntryFieldsCase.WrongValueKind)]
    [InlineData(InvalidEntryFieldsCase.NullField)]
    public void CreateRejectsFieldsThatDoNotMatchTheEventSchema(
        InvalidEntryFieldsCase testCase)
    {
        AppLogEventId eventId = testCase == InvalidEntryFieldsCase.Disallowed
            ? AppLogEventId.ApplicationStarted
            : AppLogEventId.OperationFailed;
        AppLogField[] fields = testCase switch
        {
            InvalidEntryFieldsCase.MissingRequired => [OperationField()],
            InvalidEntryFieldsCase.Disallowed => [StorageField()],
            InvalidEntryFieldsCase.Duplicate =>
            [
                OperationField(),
                FailureField(),
                OperationField(),
            ],
            InvalidEntryFieldsCase.WrongValueKind =>
            [
                new AppLogField(
                    AppLogFieldName.Operation,
                    AppLogFieldValue.FromFailure(AppLogFailureCode.IoFailure)),
                FailureField(),
            ],
            InvalidEntryFieldsCase.NullField => [null!],
            _ => throw new ArgumentOutOfRangeException(nameof(testCase)),
        };

        Assert.Throws<ArgumentException>(
            () => AppLogEntry.Create(
                eventId,
                eventId == AppLogEventId.ApplicationStarted
                    ? AppLogLevel.Information
                    : AppLogLevel.Error,
                fields));
    }

    [Fact]
    public void CreateDefensivelyCopiesFields()
    {
        var fields = new List<AppLogField>
        {
            OperationField(),
            FailureField(),
        };
        AppLogEntry entry = AppLogEntry.Create(
            AppLogEventId.OperationFailed,
            AppLogLevel.Error,
            fields);

        fields.Clear();

        Assert.Equal(2, entry.Fields.Count);
        Assert.IsType<ReadOnlyCollection<AppLogField>>(entry.Fields);
    }

    [Theory]
    [InlineData(AppLogFieldName.None)]
    [InlineData((AppLogFieldName)999)]
    public void FieldRejectsUnknownName(AppLogFieldName name)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new AppLogField(name, AppLogFieldValue.FromFailure(
                AppLogFailureCode.IoFailure)));
    }

    [Fact]
    public void FieldRejectsNullValue()
    {
        Assert.Throws<ArgumentNullException>(
            () => new AppLogField(AppLogFieldName.Failure, null!));
    }

    [Theory]
    [InlineData(FieldValueFactoryCase.Operation)]
    [InlineData(FieldValueFactoryCase.Failure)]
    [InlineData(FieldValueFactoryCase.Storage)]
    [InlineData(FieldValueFactoryCase.RedactedPath)]
    public void FieldValueFactoriesCreateAClosedUnion(FieldValueFactoryCase testCase)
    {
        RedactedLogPath path = RedactedLogPath.Create(
            RedactedLogPathScope.ConcertRoot,
            "episode.nfo");
        AppLogFieldValue value = testCase switch
        {
            FieldValueFactoryCase.Operation => AppLogFieldValue.FromOperation(
                AppLogOperationCode.WriteEntry),
            FieldValueFactoryCase.Failure => AppLogFieldValue.FromFailure(
                AppLogFailureCode.IoFailure),
            FieldValueFactoryCase.Storage => AppLogFieldValue.FromStorage(
                AppLogStorageMode.PortableData),
            FieldValueFactoryCase.RedactedPath =>
                AppLogFieldValue.FromRedactedPath(path),
            _ => throw new ArgumentOutOfRangeException(nameof(testCase)),
        };

        switch (testCase)
        {
            case FieldValueFactoryCase.Operation:
                Assert.Equal(AppLogFieldValueKind.OperationCode, value.Kind);
                Assert.Equal(AppLogOperationCode.WriteEntry, value.OperationCode);
                Assert.Null(value.FailureCode);
                break;
            case FieldValueFactoryCase.Failure:
                Assert.Equal(AppLogFieldValueKind.FailureCode, value.Kind);
                Assert.Equal(AppLogFailureCode.IoFailure, value.FailureCode);
                break;
            case FieldValueFactoryCase.Storage:
                Assert.Equal(AppLogFieldValueKind.StorageMode, value.Kind);
                Assert.Equal(AppLogStorageMode.PortableData, value.StorageMode);
                break;
            case FieldValueFactoryCase.RedactedPath:
                Assert.Equal(AppLogFieldValueKind.RedactedPath, value.Kind);
                Assert.Same(path, value.RedactedPath);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(testCase));
        }
    }

    [Theory]
    [InlineData(FieldValueFactoryCase.Operation)]
    [InlineData(FieldValueFactoryCase.Failure)]
    [InlineData(FieldValueFactoryCase.Storage)]
    [InlineData(FieldValueFactoryCase.RedactedPath)]
    public void FieldValueFactoriesRejectEmptyValues(FieldValueFactoryCase testCase)
    {
        ArgumentException exception = Assert.ThrowsAny<ArgumentException>(
            () => _ = testCase switch
            {
                FieldValueFactoryCase.Operation => AppLogFieldValue.FromOperation(
                    AppLogOperationCode.None),
                FieldValueFactoryCase.Failure => AppLogFieldValue.FromFailure(
                    AppLogFailureCode.None),
                FieldValueFactoryCase.Storage => AppLogFieldValue.FromStorage(
                    AppLogStorageMode.None),
                FieldValueFactoryCase.RedactedPath =>
                    AppLogFieldValue.FromRedactedPath(null!),
                _ => throw new ArgumentOutOfRangeException(nameof(testCase)),
            });

        if (testCase == FieldValueFactoryCase.RedactedPath)
        {
            Assert.IsType<ArgumentNullException>(exception);
        }
        else
        {
            Assert.IsType<ArgumentOutOfRangeException>(exception);
        }
    }

    [Fact]
    public void FieldValueHasNoPublicFreeFormPayload()
    {
        Assert.Empty(typeof(AppLogFieldValue).GetConstructors());
        Type[] propertyTypes = typeof(AppLogFieldValue).GetProperties()
            .Select(static property => property.PropertyType)
            .ToArray();

        Assert.DoesNotContain(typeof(string), propertyTypes);
        Assert.DoesNotContain(typeof(object), propertyTypes);
        Assert.DoesNotContain(typeof(Exception), propertyTypes);
        Assert.DoesNotContain(typeof(byte[]), propertyTypes);
    }

    [Theory]
    [InlineData(AppLogWriteOutcomeCase.Written)]
    [InlineData(AppLogWriteOutcomeCase.Degraded)]
    [InlineData(AppLogWriteOutcomeCase.Unavailable)]
    public void WriteResultsRepresentPortableAndDegradedOutcomes(
        AppLogWriteOutcomeCase testCase)
    {
        AppLogWriteResult result = testCase switch
        {
            AppLogWriteOutcomeCase.Written => AppLogWriteResult.Create(
                AppLogWriteStatus.Written,
                rotated: true),
            AppLogWriteOutcomeCase.Degraded => AppLogWriteResult.Create(
                AppLogWriteStatus.Degraded,
                failureStage: AppLogFailureStage.Write,
                failureCode: AppLogFailureCode.AccessDenied,
                temporaryDiagnosticStatus:
                    AppLogTemporaryDiagnosticStatus.Written),
            AppLogWriteOutcomeCase.Unavailable => AppLogWriteResult.Create(
                AppLogWriteStatus.Unavailable,
                rotated: true,
                failureStage: AppLogFailureStage.DirectoryCreation,
                failureCode: AppLogFailureCode.DirectoryUnavailable,
                temporaryDiagnosticStatus:
                    AppLogTemporaryDiagnosticStatus.Failed),
            _ => throw new ArgumentOutOfRangeException(nameof(testCase)),
        };

        if (testCase == AppLogWriteOutcomeCase.Written)
        {
            Assert.True(result.Rotated);
            Assert.Equal(AppLogFailureStage.None, result.FailureStage);
        }
        else if (testCase == AppLogWriteOutcomeCase.Degraded)
        {
            Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
            Assert.Equal(
                AppLogTemporaryDiagnosticStatus.Written,
                result.TemporaryDiagnosticStatus);
        }
        else
        {
            Assert.Equal(AppLogWriteStatus.Unavailable, result.Status);
            Assert.True(result.Rotated);
            Assert.Equal(
                AppLogTemporaryDiagnosticStatus.Failed,
                result.TemporaryDiagnosticStatus);
        }
    }

    [Theory]
    [InlineData(AppLogWriteStatus.Canceled)]
    [InlineData(AppLogWriteStatus.Closed)]
    public void WriteResultsRepresentNonWritingOutcomes(AppLogWriteStatus status)
    {
        AppLogWriteResult result = AppLogWriteResult.Create(status);

        Assert.Equal(status, result.Status);
        Assert.False(result.Rotated);
        Assert.Equal(AppLogFailureCode.None, result.FailureCode);
    }

    [Theory]
    [InlineData(InvalidWriteResultCase.WrittenWithFailure)]
    [InlineData(InvalidWriteResultCase.WrittenWithFailureStageOnly)]
    [InlineData(InvalidWriteResultCase.WrittenWithFailureCodeOnly)]
    [InlineData(InvalidWriteResultCase.DegradedWithoutFailure)]
    [InlineData(InvalidWriteResultCase.UnavailableWithWrittenDiagnostic)]
    [InlineData(InvalidWriteResultCase.ClosedAfterRotation)]
    public void WriteResultRejectsContradictoryState(
        InvalidWriteResultCase testCase)
    {
        Action create = testCase switch
        {
            InvalidWriteResultCase.WrittenWithFailure => () => AppLogWriteResult.Create(
                AppLogWriteStatus.Written,
                failureStage: AppLogFailureStage.Write,
                failureCode: AppLogFailureCode.IoFailure),
            InvalidWriteResultCase.WrittenWithFailureStageOnly =>
                () => AppLogWriteResult.Create(
                AppLogWriteStatus.Written,
                failureStage: AppLogFailureStage.Write),
            InvalidWriteResultCase.WrittenWithFailureCodeOnly =>
                () => AppLogWriteResult.Create(
                AppLogWriteStatus.Written,
                failureCode: AppLogFailureCode.IoFailure),
            InvalidWriteResultCase.DegradedWithoutFailure =>
                () => AppLogWriteResult.Create(AppLogWriteStatus.Degraded),
            InvalidWriteResultCase.UnavailableWithWrittenDiagnostic =>
                () => AppLogWriteResult.Create(
                AppLogWriteStatus.Unavailable,
                failureStage: AppLogFailureStage.Write,
                failureCode: AppLogFailureCode.IoFailure,
                temporaryDiagnosticStatus:
                    AppLogTemporaryDiagnosticStatus.Written),
            InvalidWriteResultCase.ClosedAfterRotation => () => AppLogWriteResult.Create(
                AppLogWriteStatus.Closed,
                rotated: true),
            _ => throw new ArgumentOutOfRangeException(nameof(testCase)),
        };

        Assert.Throws<ArgumentException>(create);
    }

    [Theory]
    [InlineData(
        AppLogDirectoryOpenStatus.Opened,
        AppLogFailureCode.None,
        true,
        false)]
    [InlineData(
        AppLogDirectoryOpenStatus.LaunchFailed,
        AppLogFailureCode.LaunchFailed,
        false,
        false)]
    [InlineData(
        AppLogDirectoryOpenStatus.DirectoryUnavailable,
        AppLogFailureCode.None,
        false,
        true)]
    public void DirectoryOpenResultsExposeOnlyStructuredState(
        AppLogDirectoryOpenStatus status,
        AppLogFailureCode failureCode,
        bool expectedOpened,
        bool expectedFailure)
    {
        if (expectedFailure)
        {
            Assert.Throws<ArgumentException>(
                () => AppLogDirectoryOpenResult.Create(status, failureCode));
            return;
        }

        AppLogDirectoryOpenResult result = AppLogDirectoryOpenResult.Create(
            status,
            failureCode);

        Assert.Equal(expectedOpened, result.IsOpened);
        Assert.Equal(failureCode, result.FailureCode);
    }

    [Fact]
    public void OperationResultsExposeNoPathOrExceptionPayload()
    {
        Type[] resultTypes =
        [
            typeof(AppLogWriteResult),
            typeof(AppLogDirectoryOpenResult),
        ];

        Assert.All(
            resultTypes,
            static type =>
            {
                Assert.Empty(type.GetConstructors());
                Type[] propertyTypes = type.GetProperties()
                    .Select(static property => property.PropertyType)
                    .ToArray();
                Assert.DoesNotContain(typeof(string), propertyTypes);
                Assert.DoesNotContain(typeof(Exception), propertyTypes);
                Assert.DoesNotContain(typeof(byte[]), propertyTypes);
            });
    }

    [Fact]
    public void PublicPortabilityAsyncMethodsUseSuffixAndCancellationToken()
    {
        Type[] serviceTypes =
        [
            typeof(IAppLogService),
            typeof(IAppLogDirectoryService),
            typeof(ISettingsService),
            typeof(IRecentConcertDirectoryService),
        ];
        MethodInfo[] methods = serviceTypes
            .SelectMany(static type => type.GetMethods())
            .Where(static method => !method.IsSpecialName)
            .ToArray();

        Assert.All(
            methods,
            static method =>
            {
                Assert.EndsWith("Async", method.Name, StringComparison.Ordinal);
                Assert.Equal(
                    typeof(CancellationToken),
                    method.GetParameters()[^1].ParameterType);
            });
    }

    [Fact]
    public void PathRedactorSeparatesDirectoryAndFileIntent()
    {
        MethodInfo[] methods = typeof(ILogPathRedactor).GetMethods();

        Assert.Equal(2, methods.Length);
        Assert.Contains(
            methods,
            static method => method.Name == "RedactDirectoryPath");
        Assert.Contains(
            methods,
            static method => method.Name == "RedactFilePath");
        Assert.All(
            methods,
            static method => Assert.Equal(
                typeof(RedactedLogPath),
                method.ReturnType));
    }

    private static IReadOnlyList<AppLogField> CreateValidFields(
        AppLogEventId eventId)
    {
        return eventId switch
        {
            AppLogEventId.ApplicationStarted or
            AppLogEventId.ApplicationStopped => [],
            AppLogEventId.PortableStorageUnavailable =>
            [
                OperationField(),
                FailureField(),
                StorageField(),
            ],
            AppLogEventId.LogRotationFailed =>
            [
                FailureField(),
                StorageField(),
            ],
            AppLogEventId.LogDirectoryOpenFailed =>
            [
                FailureField(),
                PathField(),
            ],
            AppLogEventId.SettingsLoadRecovered or
            AppLogEventId.SettingsPersistenceFailed =>
            [
                OperationField(),
                FailureField(),
                StorageField(),
            ],
            AppLogEventId.OperationFailed =>
            [
                OperationField(),
                FailureField(),
                StorageField(),
                PathField(),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(eventId)),
        };
    }

    private static AppLogField OperationField()
    {
        return new AppLogField(
            AppLogFieldName.Operation,
            AppLogFieldValue.FromOperation(AppLogOperationCode.WriteEntry));
    }

    private static AppLogField FailureField()
    {
        return new AppLogField(
            AppLogFieldName.Failure,
            AppLogFieldValue.FromFailure(AppLogFailureCode.IoFailure));
    }

    private static AppLogField StorageField()
    {
        return new AppLogField(
            AppLogFieldName.Storage,
            AppLogFieldValue.FromStorage(AppLogStorageMode.PortableData));
    }

    private static AppLogField PathField()
    {
        return new AppLogField(
            AppLogFieldName.Path,
            AppLogFieldValue.FromRedactedPath(
                RedactedLogPath.Create(
                    RedactedLogPathScope.ConcertRoot,
                    "episode.nfo")));
    }
}
