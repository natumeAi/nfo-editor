using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class UiTextTests
{
    [Fact]
    public void EveryValidationIssueCodeHasText()
    {
        AssertEveryValueHasText<ValidationIssueCode>(
            code => UiText.FormatValidationIssue(
                new ValidationIssue(code, ValidationIssueSeverity.Warning)));
    }

    [Fact]
    public void EveryNfoDocumentLoadStatusHasText()
    {
        AssertEveryValueHasText<NfoDocumentLoadStatus>(UiText.FormatNfoStatus);
    }

    [Fact]
    public void EveryImageInspectionStatusHasText()
    {
        AssertEveryValueHasText<ImageInspectionStatus>(UiText.FormatImageStatus);
    }

    [Fact]
    public void EveryWorkspaceProblemCodeHasText()
    {
        AssertEveryValueHasText<ConcertWorkspaceProblemCode>(
            code => UiText.FormatWorkspaceProblem(
                new ConcertWorkspaceProblem(
                    code,
                    ConcertWorkspaceProblemScope.Workspace)));
    }

    [Fact]
    public void EveryWorkspaceSaveStatusHasText()
    {
        AssertEveryValueHasText<ConcertWorkspaceSaveStatus>(
            UiText.FormatWorkspaceSaveStatus);
    }

    [Fact]
    public void EverySaveItemExecutionStatusHasText()
    {
        AssertEveryValueHasText<ConcertSaveItemExecutionStatus>(
            UiText.FormatSaveItemStatus);
    }

    [Fact]
    public void EverySaveProblemCodeHasText()
    {
        AssertEveryValueHasText<ConcertSaveProblemCode>(UiText.FormatSaveProblem);
    }

    [Fact]
    public void EveryFileRevealStatusHasText()
    {
        AssertEveryValueHasText<FileRevealStatus>(UiText.FormatFileRevealStatus);
    }

    [Fact]
    public void EveryLogDirectoryStatusHasText()
    {
        AssertEveryValueHasText<AppLogDirectoryOpenStatus>(
            UiText.FormatLogDirectoryStatus);
    }

    [Theory]
    [InlineData(ApplicationLifecycleSaveStatus.InMemoryOnly)]
    [InlineData(ApplicationLifecycleSaveStatus.Canceled)]
    [InlineData(ApplicationLifecycleSaveStatus.InvalidSettings)]
    [InlineData(ApplicationLifecycleSaveStatus.Failed)]
    public void EveryNonPersistedLifecycleStatusHasSafeWarning(
        ApplicationLifecycleSaveStatus status)
    {
        var result = new ApplicationLifecycleSaveResult(
            status,
            WindowPlacementCaptureStatus.Failed,
            settingsSaveStatus: null,
            SettingsFailureStage.None,
            SettingsFailureCode.None,
            SettingsTemporaryFileCleanupStatus.NotRequired);

        AssertHasText(UiText.FormatLifecycleSaveWarning(result)!);
    }

    [Fact]
    public void PersistedSettingsStillWarnWhenWindowCaptureFails()
    {
        var result = new ApplicationLifecycleSaveResult(
            ApplicationLifecycleSaveStatus.Persisted,
            WindowPlacementCaptureStatus.InvalidBounds,
            SettingsSaveStatus.Persisted,
            SettingsFailureStage.None,
            SettingsFailureCode.None,
            SettingsTemporaryFileCleanupStatus.NotRequired);

        Assert.Equal(
            AppStrings.WindowPlacementNotPersisted,
            UiText.FormatLifecycleSaveWarning(result));
    }

    [Fact]
    public void FullyPersistedLifecycleNeedsNoWarning()
    {
        var result = new ApplicationLifecycleSaveResult(
            ApplicationLifecycleSaveStatus.Persisted,
            WindowPlacementCaptureStatus.Captured,
            SettingsSaveStatus.Persisted,
            SettingsFailureStage.None,
            SettingsFailureCode.None,
            SettingsTemporaryFileCleanupStatus.NotRequired);

        Assert.Null(UiText.FormatLifecycleSaveWarning(result));
    }

    [Fact]
    public void RebuildConfirmationExplainsDeferredDestructiveSave()
    {
        Assert.Contains("内存", AppStrings.RebuildNfoMessageFormat);
        Assert.Contains("保存时", AppStrings.RebuildNfoMessageFormat);
        Assert.Contains("不会创建备份", AppStrings.RebuildNfoMessageFormat);
    }

    [Fact]
    public void UnknownValuesUseFallbackTextOrAreRejectedAtContractBoundary()
    {
        const int unknown = int.MaxValue;

        AssertHasText(UiText.FormatValidationIssue(
            new ValidationIssue(
                (ValidationIssueCode)unknown,
                ValidationIssueSeverity.Warning)));
        AssertHasText(UiText.FormatNfoStatus((NfoDocumentLoadStatus)unknown));
        AssertHasText(UiText.FormatImageStatus((ImageInspectionStatus)unknown));
        AssertHasText(UiText.FormatWorkspaceSaveStatus(
            (ConcertWorkspaceSaveStatus)unknown));
        AssertHasText(UiText.FormatSaveItemStatus(
            (ConcertSaveItemExecutionStatus)unknown));
        AssertHasText(UiText.FormatSaveProblem((ConcertSaveProblemCode)unknown));
        AssertHasText(UiText.FormatFileRevealStatus((FileRevealStatus)unknown));
        AssertHasText(UiText.FormatLogDirectoryStatus(
            (AppLogDirectoryOpenStatus)unknown));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ConcertWorkspaceProblem(
                (ConcertWorkspaceProblemCode)unknown,
                ConcertWorkspaceProblemScope.Workspace));
    }

    private static void AssertEveryValueHasText<TEnum>(
        Func<TEnum, string> formatter)
        where TEnum : struct, Enum
    {
        foreach (TEnum value in Enum.GetValues<TEnum>())
        {
            AssertHasText(formatter(value));
        }
    }

    private static void AssertHasText(string text)
    {
        Assert.False(string.IsNullOrWhiteSpace(text));
    }
}
