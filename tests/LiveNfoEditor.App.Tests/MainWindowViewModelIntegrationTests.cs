using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Workspace;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class MainWindowViewModelIntegrationTests
{
    [Fact]
    public async Task SuccessfulWriteWithFailedReloadKeepsStructuredLoadFailure()
    {
        using var fixture = ArtificialWorkspaceFixture.Create(withNfo: false);
        using ServiceProvider provider = CreateProvider();
        var service = new DelegatingWorkspaceService(
            provider.GetRequiredService<IConcertWorkspaceService>())
        {
            FailSecondOrdinaryLoad = true,
        };
        var dialogs = new RecordingDialogService();
        MainWindowViewModel viewModel = CreateViewModel(service, dialogs);

        await viewModel.InitializeAsync(
            fixture.ConcertDirectory,
            TestContext.Current.CancellationToken);
        Assert.True(viewModel.SaveCommand.CanExecute(null));

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Equal(2, service.OrdinaryLoadCount);
        Assert.True(viewModel.HasWorkspace);
        Assert.Equal(StatusPresentationKind.Error, viewModel.StatusKind);
        Assert.NotEqual(AppStrings.SaveSucceeded, viewModel.StatusMessage);
        Assert.Contains(
            dialogs.Messages,
            message => message.Message == AppStrings.SaveSucceededReloadFailed
                && message.Kind == AppMessageKind.Warning);
        Assert.DoesNotContain(
            viewModel.Issues,
            issue => issue.Message.Contains(
                fixture.BaseDirectory,
                StringComparison.OrdinalIgnoreCase)
                || issue.TargetName.Contains(
                    fixture.BaseDirectory,
                    StringComparison.OrdinalIgnoreCase));
        fixture.AssertMediaUnchanged();
    }

    [Fact]
    public async Task MediaSetChangeRequiresDiscardConfirmationBeforeReload()
    {
        using var fixture = ArtificialWorkspaceFixture.Create(withNfo: false);
        using ServiceProvider provider = CreateProvider();
        var service = new DelegatingWorkspaceService(
            provider.GetRequiredService<IConcertWorkspaceService>());
        var dialogs = new RecordingDialogService();
        MainWindowViewModel viewModel = CreateViewModel(service, dialogs);
        await viewModel.InitializeAsync(
            fixture.ConcertDirectory,
            TestContext.Current.CancellationToken);
        fixture.AddSecondEmptyMediaFile();

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Equal(1, service.OrdinaryLoadCount);
        Assert.Equal(0, service.PartialImageReloadCount);
        Assert.Equal(1, dialogs.RequiredReloadConfirmationCount);
        Assert.Equal(1, viewModel.Workspace?.Episodes.Count);
        Assert.True(viewModel.IsDirty);
        Assert.True(viewModel.RequiresReload);
        Assert.Equal(
            UiText.FormatWorkspaceSaveStatus(
                ConcertWorkspaceSaveStatus.MediaChanged),
            viewModel.StatusMessage);
        Assert.Empty(dialogs.Messages);

        dialogs.ConfirmRequiredReloadDiscardResult = true;
        await viewModel.ReloadCommand.ExecuteAsync(null);

        Assert.Equal(2, service.OrdinaryLoadCount);
        Assert.Equal(2, dialogs.RequiredReloadConfirmationCount);
        Assert.Equal(2, viewModel.Workspace?.Episodes.Count);
        Assert.False(viewModel.RequiresReload);
        fixture.AssertMediaUnchanged();
    }

    [Fact]
    public async Task ItemSaveProblemUsesNfoBasenameWithoutAbsolutePath()
    {
        using var fixture = ArtificialWorkspaceFixture.Create(withNfo: true);
        using ServiceProvider provider = CreateProvider();
        var service = new DelegatingWorkspaceService(
            provider.GetRequiredService<IConcertWorkspaceService>());
        var dialogs = new RecordingDialogService();
        MainWindowViewModel viewModel = CreateViewModel(service, dialogs);
        await viewModel.InitializeAsync(
            fixture.ConcertDirectory,
            TestContext.Current.CancellationToken);
        viewModel.ShowTitle = "修改后的标题";
        using FileStream lockedNfo = new(
            fixture.ShowNfoPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Contains(
            viewModel.Issues,
            issue => string.Equals(
                issue.TargetName,
                "tvshow.nfo",
                StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            viewModel.Issues,
            issue => issue.Message.Contains(
                fixture.BaseDirectory,
                StringComparison.OrdinalIgnoreCase)
                || issue.TargetName.Contains(
                    fixture.BaseDirectory,
                    StringComparison.OrdinalIgnoreCase));
        fixture.AssertMediaUnchanged();
    }

    [Fact]
    public async Task ConfirmedRebuildShowsPendingStateAndCannotBeRequestedTwice()
    {
        using var fixture = ArtificialWorkspaceFixture.Create(withNfo: true);
        fixture.WriteMalformedShowNfo();
        using ServiceProvider provider = CreateProvider();
        var service = new DelegatingWorkspaceService(
            provider.GetRequiredService<IConcertWorkspaceService>());
        var dialogs = new RecordingDialogService
        {
            ConfirmRebuild = true,
        };
        MainWindowViewModel viewModel = CreateViewModel(service, dialogs);
        await viewModel.InitializeAsync(
            fixture.ConcertDirectory,
            TestContext.Current.CancellationToken);
        Assert.True(viewModel.ShowNfoCanLocate);
        Assert.True(viewModel.RebuildShowNfoCommand.CanExecute(null));

        viewModel.RebuildShowNfoCommand.Execute(null);

        Assert.Equal("tvshow.nfo", dialogs.RebuildFileName);
        Assert.Equal(AppStrings.NfoPendingRebuild, viewModel.ShowNfoStatusText);
        Assert.False(viewModel.ShowNfoCanRebuild);
        Assert.False(viewModel.RebuildShowNfoCommand.CanExecute(null));
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public async Task CanceledImageSelectionAndFileLocationAreNotErrors()
    {
        using var fixture = ArtificialWorkspaceFixture.Create(withNfo: true);
        using ServiceProvider provider = CreateProvider();
        var service = new DelegatingWorkspaceService(
            provider.GetRequiredService<IConcertWorkspaceService>());
        var dialogs = new RecordingDialogService();
        MainWindowViewModel viewModel = CreateViewModel(
            service,
            dialogs,
            new CanceledFileRevealService());
        await viewModel.InitializeAsync(
            fixture.ConcertDirectory,
            TestContext.Current.CancellationToken);

        await viewModel.Poster.SelectCommand.ExecuteAsync(null);
        Assert.Equal(AppStrings.OperationCanceled, viewModel.StatusMessage);
        Assert.Equal(StatusPresentationKind.Neutral, viewModel.StatusKind);

        await viewModel.LocateShowNfoCommand.ExecuteAsync(null);
        Assert.Equal(AppStrings.OperationCanceled, viewModel.StatusMessage);
        Assert.Equal(StatusPresentationKind.Warning, viewModel.StatusKind);
    }

    [Fact]
    public async Task FailedPartialImageReloadUsesMigrationAgainOnReloadCommand()
    {
        using var fixture = ArtificialWorkspaceFixture.Create(withNfo: true);
        fixture.AddReadOnlyPosterAndReplacement();
        using ServiceProvider provider = CreateProvider();
        var service = new DelegatingWorkspaceService(
            provider.GetRequiredService<IConcertWorkspaceService>())
        {
            FailPartialReloadAttempts = 1,
        };
        var dialogs = new RecordingDialogService
        {
            SelectedImagePath = fixture.ExternalReplacementPath,
        };
        MainWindowViewModel viewModel = CreateViewModel(
            service,
            dialogs,
            previewSourceFactory: new FailingPreviewSourceFactory());
        await viewModel.InitializeAsync(
            fixture.ConcertDirectory,
            TestContext.Current.CancellationToken);
        await viewModel.Poster.SelectCommand.ExecuteAsync(null);
        Assert.True(viewModel.Poster.IsDirty);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Equal(1, service.OrdinaryLoadCount);
        Assert.Equal(1, service.PartialImageReloadCount);
        Assert.True(viewModel.RequiresReload);
        Assert.Equal(0, dialogs.RequiredReloadConfirmationCount);

        await viewModel.ReloadCommand.ExecuteAsync(null);

        Assert.Equal(1, service.OrdinaryLoadCount);
        Assert.Equal(2, service.PartialImageReloadCount);
        Assert.Equal(0, dialogs.RequiredReloadConfirmationCount);
        Assert.False(viewModel.RequiresReload);
        Assert.Equal(AppStrings.ImagePartialReloaded, viewModel.StatusMessage);
        fixture.AssertMediaUnchanged();
    }

    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddLiveNfoEditorApplication();
        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });
    }

    private static MainWindowViewModel CreateViewModel(
        IConcertWorkspaceService workspaceService,
        IAppDialogService dialogService,
        IFileRevealService? fileRevealService = null,
        IImagePreviewSourceFactory? previewSourceFactory = null)
    {
        return new MainWindowViewModel(
            workspaceService,
            dialogService,
            previewSourceFactory ?? new RejectingPreviewSourceFactory(),
            fileRevealService ?? new RejectingFileRevealService(),
            new RejectingLogDirectoryService());
    }

    private sealed class DelegatingWorkspaceService : IConcertWorkspaceService
    {
        private readonly IConcertWorkspaceService inner;

        public DelegatingWorkspaceService(IConcertWorkspaceService inner)
        {
            this.inner = inner;
        }

        public bool FailSecondOrdinaryLoad { get; init; }

        public int OrdinaryLoadCount { get; private set; }

        public int PartialImageReloadCount { get; private set; }

        public int FailPartialReloadAttempts { get; init; }

        public Task<ConcertWorkspaceLoadResult> LoadAsync(
            string concertDirectory,
            CancellationToken cancellationToken)
        {
            OrdinaryLoadCount++;
            string loadDirectory = FailSecondOrdinaryLoad && OrdinaryLoadCount == 2
                ? Path.Combine(concertDirectory, "不存在的目录")
                : concertDirectory;
            return inner.LoadAsync(loadDirectory, cancellationToken);
        }

        public Task<ConcertWorkspaceLoadResult> ReloadAfterPartialImageSaveAsync(
            ConcertWorkspace workspace,
            CancellationToken cancellationToken)
        {
            PartialImageReloadCount++;
            if (PartialImageReloadCount <= FailPartialReloadAttempts)
            {
                return inner.LoadAsync(
                    Path.Combine(workspace.ConcertDirectory, "不存在的目录"),
                    cancellationToken);
            }

            return inner.ReloadAfterPartialImageSaveAsync(
                workspace,
                cancellationToken);
        }

        public void SetShowTitle(ConcertWorkspace workspace, string title) =>
            inner.SetShowTitle(workspace, title);

        public void SetShowYear(ConcertWorkspace workspace, int? year) =>
            inner.SetShowYear(workspace, year);

        public void SetShowPlot(ConcertWorkspace workspace, string? plot) =>
            inner.SetShowPlot(workspace, plot);

        public void SetEpisodeTitle(
            ConcertWorkspace workspace,
            Guid episodeId,
            string title) => inner.SetEpisodeTitle(workspace, episodeId, title);

        public void SetEpisodePlot(
            ConcertWorkspace workspace,
            Guid episodeId,
            string? plot) => inner.SetEpisodePlot(workspace, episodeId, plot);

        public void SetDayAiredDate(
            ConcertWorkspace workspace,
            Guid dayGroupId,
            DateOnly? airedDate) =>
            inner.SetDayAiredDate(workspace, dayGroupId, airedDate);

        public void ResetDayAiredDate(
            ConcertWorkspace workspace,
            Guid dayGroupId) => inner.ResetDayAiredDate(workspace, dayGroupId);

        public void SetUngroupedEpisodeAiredDate(
            ConcertWorkspace workspace,
            Guid episodeId,
            DateOnly? airedDate) =>
            inner.SetUngroupedEpisodeAiredDate(workspace, episodeId, airedDate);

        public EpisodeRenumberingPreview CreateRenumberingPreview(
            ConcertWorkspace workspace) =>
            inner.CreateRenumberingPreview(workspace);

        public bool TryApplyRenumbering(
            ConcertWorkspace workspace,
            EpisodeRenumberingPreview preview) =>
            inner.TryApplyRenumbering(workspace, preview);

        public Task<ImageInspectionResult> SelectImageReplacementAsync(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose,
            string sourceFilePath,
            CancellationToken cancellationToken) =>
            inner.SelectImageReplacementAsync(
                workspace,
                purpose,
                sourceFilePath,
                cancellationToken);

        public void RequestImageDeletion(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose) =>
            inner.RequestImageDeletion(workspace, purpose);

        public void KeepImage(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose) => inner.KeepImage(workspace, purpose);

        public Task<ImagePreviewResult> CreateImagePreviewAsync(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose,
            int maximumPixelWidth,
            int maximumPixelHeight,
            CancellationToken cancellationToken) =>
            inner.CreateImagePreviewAsync(
                workspace,
                purpose,
                maximumPixelWidth,
                maximumPixelHeight,
                cancellationToken);

        public bool RequestNfoRebuild(
            ConcertWorkspace workspace,
            Guid documentId) => inner.RequestNfoRebuild(workspace, documentId);

        public Task<ConcertWorkspaceSaveResult> SaveAsync(
            ConcertWorkspace workspace,
            CancellationToken cancellationToken) =>
            inner.SaveAsync(workspace, cancellationToken);

        public Task<ConcertWorkspaceSaveResult> RetryAsync(
            ConcertWorkspace workspace,
            IEnumerable<Guid> itemIds,
            IEnumerable<Guid>? forceOverwriteItemIds,
            CancellationToken cancellationToken) =>
            inner.RetryAsync(
                workspace,
                itemIds,
                forceOverwriteItemIds,
                cancellationToken);
    }

    private sealed class RecordingDialogService : IAppDialogService
    {
        public List<(string Message, AppMessageKind Kind)> Messages { get; } = [];

        public bool ConfirmRebuild { get; init; }

        public bool ConfirmRequiredReloadDiscardResult { get; set; }

        public int RequiredReloadConfirmationCount { get; private set; }

        public string? RebuildFileName { get; private set; }

        public string? SelectedImagePath { get; init; }

        public string? SelectConcertDirectory(string? initialDirectory) => null;

        public string? SelectImageFile(ImageAssetPurpose purpose) =>
            SelectedImagePath;

        public UnsavedChangesChoice ConfirmUnsavedChanges() =>
            UnsavedChangesChoice.Cancel;

        public bool ConfirmRequiredReloadDiscard()
        {
            RequiredReloadConfirmationCount++;
            return ConfirmRequiredReloadDiscardResult;
        }

        public bool ConfirmImageDeletion(ImageAssetPurpose purpose) => false;

        public bool ConfirmNfoRebuild(string fileName)
        {
            RebuildFileName = fileName;
            return ConfirmRebuild;
        }

        public bool ConfirmRenumbering(EpisodeRenumberingPreview preview) => false;

        public SaveRecoverySelection? SelectSaveRecovery(
            IReadOnlyList<SaveRecoveryOption> options) => null;

        public bool ConfirmForceOverwrite(IReadOnlyList<string> itemNames) => false;

        public void ShowMessage(string message, AppMessageKind kind) =>
            Messages.Add((message, kind));
    }

    private sealed class RejectingPreviewSourceFactory : IImagePreviewSourceFactory
    {
        public ImagePreviewSourceResult Create(ImagePreviewData previewData) =>
            throw new Xunit.Sdk.XunitException(
                "The fixture does not contain image assets.");
    }

    private sealed class FailingPreviewSourceFactory : IImagePreviewSourceFactory
    {
        public ImagePreviewSourceResult Create(ImagePreviewData previewData) =>
            ImagePreviewSourceResult.CreateFailure();
    }

    private sealed class RejectingFileRevealService : IFileRevealService
    {
        public Task<FileRevealResult> RevealAsync(
            string nfoFilePath,
            CancellationToken cancellationToken) =>
            throw new Xunit.Sdk.XunitException(
                "The integration test must not launch Explorer.");
    }

    private sealed class CanceledFileRevealService : IFileRevealService
    {
        public Task<FileRevealResult> RevealAsync(
            string nfoFilePath,
            CancellationToken cancellationToken) => Task.FromResult(
                FileRevealResult.Create(FileRevealStatus.Canceled));
    }

    private sealed class RejectingLogDirectoryService : IAppLogDirectoryService
    {
        public Task<AppLogDirectoryOpenResult> OpenAsync(
            CancellationToken cancellationToken) =>
            throw new Xunit.Sdk.XunitException(
                "The integration test must not open the log directory.");
    }

    private sealed class ArtificialWorkspaceFixture : IDisposable
    {
        private const string FirstMediaFileName = "人工演出 DAY1 PART1.mkv";
        private const string SecondMediaFileName = "人工演出 DAY1 PART2.strm";
        private readonly List<MediaState> mediaStates = [];

        private ArtificialWorkspaceFixture(string baseDirectory, bool withNfo)
        {
            BaseDirectory = baseDirectory;
            ConcertDirectory = Path.Combine(baseDirectory, "人工演出");
            Directory.CreateDirectory(ConcertDirectory);
            ShowNfoPath = Path.Combine(ConcertDirectory, "tvshow.nfo");
            ExternalReplacementPath = Path.Combine(
                baseDirectory,
                "明确选择的替换图片.jpg");
            AddMedia(FirstMediaFileName);
            if (withNfo)
            {
                WriteNfo();
            }
        }

        public string BaseDirectory { get; }

        public string ConcertDirectory { get; }

        public string ShowNfoPath { get; }

        public string ExternalReplacementPath { get; }

        public static ArtificialWorkspaceFixture Create(bool withNfo)
        {
            string parent = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.App.Tests");
            Directory.CreateDirectory(parent);
            string baseDirectory = Path.Combine(parent, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(baseDirectory);
            return new ArtificialWorkspaceFixture(baseDirectory, withNfo);
        }

        public void AddSecondEmptyMediaFile()
        {
            AddMedia(SecondMediaFileName);
        }

        public void WriteMalformedShowNfo()
        {
            File.WriteAllText(
                ShowNfoPath,
                "<tvshow><title>人工演出</tvshow>");
        }

        public void AddReadOnlyPosterAndReplacement()
        {
            string posterPath = Path.Combine(ConcertDirectory, "poster.png");
            WriteImage(posterPath, new PngBitmapEncoder());
            File.SetAttributes(posterPath, FileAttributes.ReadOnly);
            WriteImage(
                ExternalReplacementPath,
                new JpegBitmapEncoder { QualityLevel = 90 });
        }

        public void AssertMediaUnchanged()
        {
            foreach (MediaState expected in mediaStates)
            {
                var actual = new FileInfo(expected.Path);
                actual.Refresh();
                Assert.True(actual.Exists);
                Assert.Equal(0, actual.Length);
                Assert.Equal(expected.LastWriteTimeUtc, actual.LastWriteTimeUtc);
            }
        }

        public void Dispose()
        {
            string expectedParent = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(Path.Combine(
                    Path.GetTempPath(),
                    "LiveNfoEditor.App.Tests")));
            string resolvedBase = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(BaseDirectory));
            string expectedPrefix = string.Concat(
                expectedParent,
                Path.DirectorySeparatorChar);
            if (!resolvedBase.StartsWith(
                expectedPrefix,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "The artificial fixture escaped its controlled temporary root.");
            }

            if (Directory.Exists(resolvedBase))
            {
                foreach (string filePath in Directory.EnumerateFiles(
                    resolvedBase,
                    "*",
                    SearchOption.AllDirectories))
                {
                    File.SetAttributes(filePath, FileAttributes.Normal);
                }

                Directory.Delete(resolvedBase, recursive: true);
            }
        }

        private void AddMedia(string fileName)
        {
            string path = Path.Combine(ConcertDirectory, fileName);
            using (File.Create(path))
            {
            }

            DateTime timestamp = new(
                2024,
                2,
                3,
                4,
                5 + mediaStates.Count,
                6,
                DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, timestamp);
            mediaStates.Add(new MediaState(path, timestamp));
        }

        private void WriteNfo()
        {
            new XDocument(
                new XElement(
                    "tvshow",
                    new XElement("title", "人工演出"),
                    new XElement("year", "2024"),
                    new XElement("plot", "人工简介")))
                .Save(ShowNfoPath);
            string episodeNfoPath = Path.Combine(
                ConcertDirectory,
                Path.ChangeExtension(FirstMediaFileName, ".nfo"));
            new XDocument(
                new XElement(
                    "episodedetails",
                    new XElement("title", "第一部分"),
                    new XElement("season", "1"),
                    new XElement("episode", "1")))
                .Save(episodeNfoPath);
        }

        private static void WriteImage(string path, BitmapEncoder encoder)
        {
            const int width = 8;
            const int height = 6;
            const int bytesPerPixel = 4;
            int stride = width * bytesPerPixel;
            var pixels = new byte[stride * height];
            for (int offset = 0; offset < pixels.Length; offset += bytesPerPixel)
            {
                pixels[offset] = 40;
                pixels[offset + 1] = 120;
                pixels[offset + 2] = 220;
                pixels[offset + 3] = 255;
            }

            BitmapSource source = BitmapSource.Create(
                width,
                height,
                96,
                96,
                PixelFormats.Bgra32,
                palette: null,
                pixels,
                stride);
            source.Freeze();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using FileStream stream = new(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);
            encoder.Save(stream);
        }

        private sealed record MediaState(string Path, DateTime LastWriteTimeUtc);
    }
}
