using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.App.Views;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Portability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LiveNfoEditor.App.Tests;

#pragma warning disable WPF0001 // ThemeMode is the .NET 10 WPF boundary under test.

[Collection(WpfStaTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.EndToEnd)]
public sealed class MainWindowShellTests
{
    [Fact]
    public Task CompleteArtificialConcertWorkflowSavesAndReloadsClean()
    {
        return StaTestThread.RunAsync(
            RunWorkflowAsync,
            TimeSpan.FromSeconds(60));
    }

    private static async Task RunWorkflowAsync()
    {
        using var fixture = ArtificialConcertFixture.Create();
        LiveNfoEditor.App.App? application = null;
        ServiceProvider? provider = null;
        MainWindow? window = null;
        try
        {
            application = new LiveNfoEditor.App.App();
            application.InitializeComponent();
            Assert.Same(application, Application.Current);

            var dialog = new WorkflowDialogService(
                fixture.ConcertDirectory,
                fixture.ExternalPosterPath);
            var lifecycle = new StubApplicationLifecycleService();
            var fileReveal = new RejectingFileRevealService();
            var services = new ServiceCollection();
            services.AddLiveNfoEditorApplication();
            services.RemoveAll<IAppDialogService>();
            services.AddSingleton<IAppDialogService>(dialog);
            services.RemoveAll<IApplicationLifecycleService>();
            services.AddSingleton<IApplicationLifecycleService>(lifecycle);
            services.RemoveAll<IFileRevealService>();
            services.AddSingleton<IFileRevealService>(fileReveal);
            provider = services.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateOnBuild = true,
                    ValidateScopes = true,
                });
            window = provider.GetRequiredService<MainWindow>();
            MainWindowViewModel viewModel =
                provider.GetRequiredService<MainWindowViewModel>();
            viewModel.ShowStartupStatus(
                AppStrings.SettingsUsingDefaults,
                StatusPresentationKind.Warning);

            window.Measure(new Size(1120, 760));
            window.Arrange(new Rect(0, 0, 1120, 760));
            window.UpdateLayout();
            AssertShellContract(window, viewModel);

            window.Show();
            await PumpDispatcherAsync(window);
            Assert.True(window.IsVisible);
            Assert.True(window.IsLoaded);
            Assert.NotNull(PresentationSource.FromVisual(window));
            Assert.NotEqual(IntPtr.Zero, new WindowInteropHelper(window).Handle);

            Button openButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.OpenFolder));
            Click(openButton);
            await PumpUntilAsync(
                window,
                () => viewModel.HasWorkspace && !viewModel.IsBusy,
                "The concert workspace did not finish loading.");

            Assert.Equal(fixture.ConcertDirectory, viewModel.CurrentDirectory);
            Assert.Contains(
                viewModel.Issues,
                issue => issue.Message == AppStrings.SettingsUsingDefaults);
            Assert.Equal(3, viewModel.DayGroups.SelectMany(
                static group => group.Episodes).Count()
                + viewModel.UngroupedEpisodes.Count);
            DayGroupViewModel dayGroup = Assert.Single(viewModel.DayGroups);
            Assert.True(dayGroup.IsMixed);
            Assert.Single(viewModel.UngroupedEpisodes);
            Assert.All(
                GetVisualDescendants(window).OfType<DataGrid>().Where(grid =>
                    HasAutomationName(grid, dayGroup.Header)
                    || HasAutomationName(grid, AppStrings.UngroupedEpisodes)),
                static grid => Assert.False(grid.AutoGenerateColumns));
            Assert.True(viewModel.Poster.HasPreview);

            Button loadedOpenButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.OpenFolder));
            Button loadedReloadButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.Reload));
            Button loadedSaveButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.Save));
            Button loadedLogsButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.OpenLogs));
            await AssertThemeModeAsync(
                application,
                window,
                ThemeMode.Dark,
                loadedOpenButton,
                loadedSaveButton);
            await AssertThemeModeAsync(
                application,
                window,
                ThemeMode.Light,
                loadedOpenButton,
                loadedSaveButton);
            await AssertThemeModeAsync(
                application,
                window,
                ThemeMode.System,
                loadedOpenButton,
                loadedSaveButton);
            await AssertToolbarFocusOrderAsync(
                window,
                loadedOpenButton,
                loadedReloadButton,
                loadedSaveButton,
                loadedLogsButton);

            EpisodeItemViewModel missingNfoEpisode = Assert.Single(
                viewModel.UngroupedEpisodes);
            Assert.False(missingNfoEpisode.LocateNfoCommand.CanExecute(null));
            Assert.False(missingNfoEpisode.RebuildNfoCommand.CanExecute(null));
            Assert.False(viewModel.Fanart.DeleteCommand.CanExecute(null));
            Assert.True(viewModel.Poster.DeleteCommand.CanExecute(null));

            string longTitle = string.Concat(Enumerable.Repeat(
                "现场演唱会超长中文标题",
                24));
            string longPlot = string.Join(
                "\n",
                Enumerable.Repeat(
                    "这是用于验证长中文简介、换行与结构化 XML 保存的人工内容。",
                    30));
            SetBoundText(
                FindVisual<TextBox>(
                    window,
                    item => HasAutomationName(item, AppStrings.ShowTitle)),
                longTitle);
            SetBoundText(
                FindVisual<TextBox>(
                    window,
                    item => HasAutomationName(item, AppStrings.ShowYear)),
                "2026");
            SetBoundText(
                FindVisual<TextBox>(
                    window,
                    item => HasAutomationName(item, AppStrings.ShowPlot)),
                longPlot);
            Assert.Equal(longTitle, viewModel.ShowTitle);
            Assert.Equal("2026", viewModel.ShowYear);
            Assert.Equal(longPlot, viewModel.ShowPlot);

            await AssertNarrowWindowLayoutAsync(window);

            TabControl tabs = FindVisual<TabControl>(window, static _ => true);
            tabs.SelectedIndex = 1;
            await PumpDispatcherAsync(window);
            window.UpdateLayout();

            DataGrid dayGrid = FindVisual<DataGrid>(
                window,
                item => item.DataContext is DayGroupViewModel);
            dayGrid.SelectedItem = dayGroup.Episodes[1];
            await PumpDispatcherAsync(window);
            EpisodeItemViewModel selectedEpisode = Assert.IsType<EpisodeItemViewModel>(
                viewModel.SelectedEpisode);
            Assert.Same(dayGroup.Episodes[1], selectedEpisode);
            const string episodeTitle = "第二段已编辑标题";
            const string episodePlot = "第二段简介第一行\n第二段简介第二行";
            SetBoundText(
                FindVisual<TextBox>(
                    window,
                    item => HasAutomationName(item, AppStrings.DisplayTitle)),
                episodeTitle);
            SetBoundText(
                FindVisual<TextBox>(
                    window,
                    item => HasAutomationName(item, AppStrings.EpisodePlot)),
                episodePlot);
            Assert.Equal(episodeTitle, selectedEpisode.Title);
            Assert.Equal(episodePlot, selectedEpisode.Plot);

            var unifiedDayDate = new DateTime(2026, 7, 10);
            Assert.Null(dayGroup.SelectedDate);
            dayGroup.ClearDateCommand.Execute(null);
            Assert.False(dayGroup.IsMixed);
            Assert.All(dayGroup.Episodes, static episode =>
                Assert.Null(episode.AiredDate));
            DatePicker dayPicker = FindVisual<DatePicker>(
                window,
                static item => item.DataContext is DayGroupViewModel);
            SetBoundDate(dayPicker, unifiedDayDate);
            Assert.False(dayGroup.IsMixed);
            Assert.All(
                dayGroup.Episodes,
                episode => Assert.Equal(unifiedDayDate, episode.AiredDate));

            var ungroupedDate = new DateTime(2026, 7, 11);
            EpisodeItemViewModel ungroupedEpisode = Assert.Single(
                viewModel.UngroupedEpisodes);
            DataGrid ungroupedGrid = FindVisual<DataGrid>(
                window,
                item => HasAutomationName(item, AppStrings.UngroupedEpisodes));
            ungroupedGrid.SelectedItem = ungroupedEpisode;
            await PumpDispatcherAsync(window);
            Assert.Same(ungroupedEpisode, viewModel.SelectedEpisode);
            DatePicker ungroupedPicker = FindVisual<DatePicker>(
                window,
                static item => item.DataContext is EpisodeItemViewModel
                { IsUngrouped: true });
            SetBoundDate(ungroupedPicker, ungroupedDate);
            Assert.Equal(
                ungroupedDate,
                ungroupedEpisode.AiredDate);

            Button renumberButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.Renumber));
            Click(renumberButton);
            Assert.Equal(1, dialog.RenumberConfirmationCount);
            Assert.NotNull(dialog.RenumberingPreview);
            EpisodeItemViewModel[] orderedEpisodes =
            [
                .. viewModel.DayGroups.SelectMany(static group => group.Episodes),
                .. viewModel.UngroupedEpisodes,
            ];
            Assert.Equal(
                [1, 1, 1],
                orderedEpisodes.Select(static episode => episode.SeasonNumber));
            Assert.Equal(
                [1, 2, 3],
                orderedEpisodes.Select(static episode => episode.EpisodeNumber));

            tabs.SelectedIndex = 0;
            await PumpDispatcherAsync(window);
            window.UpdateLayout();
            Button posterSelectButton = FindVisual<Button>(
                window,
                item => ReferenceEquals(
                    item.Command,
                    viewModel.Poster.SelectCommand));
            Click(posterSelectButton);
            await PumpUntilAsync(
                window,
                () => dialog.ImageSelectionCount == 1
                    && viewModel.Poster.IsDirty
                    && !viewModel.IsBusy,
                "The selected poster did not reach the edit session.");
            Assert.True(viewModel.Poster.HasPreview);
            Assert.True(viewModel.Poster.PreviewSource?.IsFrozen);
            Assert.True(viewModel.Poster.KeepCommand.CanExecute(null));

            await viewModel.Poster.KeepCommand.ExecuteAsync(null);
            Assert.False(viewModel.IsBusy);
            Assert.NotEqual(StatusPresentationKind.Busy, viewModel.StatusKind);
            Assert.False(viewModel.Poster.IsDirty);

            Click(posterSelectButton);
            await PumpUntilAsync(
                window,
                () => dialog.ImageSelectionCount == 2
                    && viewModel.Poster.IsDirty
                    && !viewModel.IsBusy,
                "The poster replacement was not selected again after undo.");

            Assert.True(viewModel.IsDirty);
            Button saveButton = FindVisual<Button>(
                window,
                item => HasAutomationName(item, AppStrings.Save));
            Click(saveButton);
            await PumpUntilAsync(
                window,
                () => !viewModel.IsBusy
                    && !viewModel.IsDirty
                    && string.Equals(
                        viewModel.StatusMessage,
                        AppStrings.SaveSucceeded,
                        StringComparison.Ordinal),
                "The unified save did not complete and reload cleanly.");

            Assert.False(viewModel.RequiresReload);
            Assert.True(viewModel.Poster.HasPreview);
            AssertSavedNfo(
                fixture,
                longTitle,
                longPlot,
                episodeTitle,
                episodePlot,
                DateOnly.FromDateTime(unifiedDayDate),
                DateOnly.FromDateTime(ungroupedDate));
            Assert.Equal(
                File.ReadAllBytes(fixture.ExternalPosterPath),
                File.ReadAllBytes(fixture.ManagedPosterPath));
            fixture.AssertMediaUnchanged();

            TextBox titleBox = FindVisual<TextBox>(
                window,
                item => HasAutomationName(item, AppStrings.ShowTitle));
            SetBoundText(titleBox, string.Concat(longTitle, "（未保存）"));
            Assert.True(viewModel.IsDirty);

            window.Close();
            await PumpUntilAsync(
                window,
                () => !window.IsVisible,
                "The window did not finish the confirmed discard close.");
            Assert.Null(PresentationSource.FromVisual(window));
            Assert.Equal(1, dialog.UnsavedConfirmationCount);
            Assert.Equal(1, lifecycle.SaveCount);
            Assert.Equal(0, fileReveal.CallCount);
        }
        finally
        {
            if (window?.IsVisible == true)
            {
                window.Hide();
            }

            application?.Shutdown();
            provider?.Dispose();
        }
    }

    private static void AssertShellContract(
        MainWindow window,
        MainWindowViewModel viewModel)
    {
        Assert.Same(viewModel, window.DataContext);
        Assert.Equal(760, window.MinWidth);
        Assert.Equal(480, window.MinHeight);
        AssertKeyBinding(
            window,
            Key.O,
            ModifierKeys.Control,
            nameof(MainWindowViewModel.OpenFolderCommand));
        AssertKeyBinding(
            window,
            Key.S,
            ModifierKeys.Control,
            nameof(MainWindowViewModel.SaveCommand));
        AssertKeyBinding(
            window,
            Key.F5,
            ModifierKeys.None,
            nameof(MainWindowViewModel.ReloadCommand));

        IReadOnlyList<DependencyObject> descendants =
            GetLogicalDescendants(window).ToArray();
        AssertToolbarBinding(
            descendants,
            nameof(MainWindowViewModel.OpenFolderCommand),
            AppStrings.OpenFolder);
        AssertToolbarBinding(
            descendants,
            nameof(MainWindowViewModel.ReloadCommand),
            AppStrings.Reload);
        AssertToolbarBinding(
            descendants,
            nameof(MainWindowViewModel.SaveCommand),
            AppStrings.Save);
        AssertToolbarBinding(
            descendants,
            nameof(MainWindowViewModel.OpenLogsCommand),
            AppStrings.OpenLogs);
        AssertImageRegion(descendants, AppStrings.Poster, 210, 315);
        AssertImageRegion(descendants, AppStrings.Fanart, 400, 225);
    }

    private static void AssertSavedNfo(
        ArtificialConcertFixture fixture,
        string expectedTitle,
        string expectedPlot,
        string expectedEpisodeTitle,
        string expectedEpisodePlot,
        DateOnly expectedDayDate,
        DateOnly expectedUngroupedDate)
    {
        XDocument show = XDocument.Load(
            fixture.ShowNfoPath,
            LoadOptions.PreserveWhitespace);
        Assert.Equal(expectedTitle, show.Root?.Element("title")?.Value);
        Assert.Equal("2026", show.Root?.Element("year")?.Value);
        Assert.Equal(expectedPlot, show.Root?.Element("plot")?.Value);
        Assert.Equal("Rock", show.Root?.Element("genre")?.Value);
        Assert.Equal(
            "manual",
            show.Root?.Element("genre")?.Attribute("source")?.Value);

        AssertEpisodeNfo(
            fixture.DayOnePartOneNfoPath,
            expectedDayDate,
            expectedEpisodeNumber: 1);
        XDocument firstEpisode = XDocument.Load(
            fixture.DayOnePartOneNfoPath,
            LoadOptions.PreserveWhitespace);
        Assert.Equal("preserve-me", firstEpisode.Root?.Element("custom")?.Value);
        AssertEpisodeNfo(
            fixture.DayOnePartTwoNfoPath,
            expectedDayDate,
            expectedEpisodeNumber: 2);
        XDocument secondEpisode = XDocument.Load(
            fixture.DayOnePartTwoNfoPath,
            LoadOptions.PreserveWhitespace);
        Assert.Equal(expectedEpisodeTitle, secondEpisode.Root?.Element("title")?.Value);
        Assert.Equal(expectedEpisodePlot, secondEpisode.Root?.Element("plot")?.Value);
        Assert.True(File.Exists(fixture.UngroupedNfoPath));
        AssertEpisodeNfo(
            fixture.UngroupedNfoPath,
            expectedUngroupedDate,
            expectedEpisodeNumber: 3);
    }

    private static async Task AssertThemeModeAsync(
        LiveNfoEditor.App.App application,
        MainWindow window,
        ThemeMode themeMode,
        Button openButton,
        Button saveButton)
    {
        application.ThemeMode = themeMode;
        await PumpDispatcherAsync(window);

        Assert.Equal(themeMode, application.ThemeMode);
        Assert.True(window.IsVisible);
        AssertPositiveLayout(openButton);
        AssertPositiveLayout(saveButton);
        TabControl tabs = FindVisual<TabControl>(window, static _ => true);
        AssertPositiveLayout(tabs);
    }

    private static async Task AssertToolbarFocusOrderAsync(
        MainWindow window,
        Button openButton,
        Button reloadButton,
        Button saveButton,
        Button logsButton)
    {
        _ = window.Activate();
        await PumpDispatcherAsync(window);

        FocusManager.SetFocusedElement(window, openButton);
        Assert.Same(openButton, FocusManager.GetFocusedElement(window));
        Assert.True(openButton.MoveFocus(
            new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.Same(reloadButton, FocusManager.GetFocusedElement(window));
        Assert.True(reloadButton.MoveFocus(
            new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.Same(saveButton, FocusManager.GetFocusedElement(window));
        Assert.True(saveButton.MoveFocus(
            new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.Same(logsButton, FocusManager.GetFocusedElement(window));
    }

    private static async Task AssertNarrowWindowLayoutAsync(MainWindow window)
    {
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        await PumpDispatcherAsync(window);
        window.UpdateLayout();

        Button openButton = FindVisual<Button>(
            window,
            item => HasAutomationName(item, AppStrings.OpenFolder));
        Button reloadButton = FindVisual<Button>(
            window,
            item => HasAutomationName(item, AppStrings.Reload));
        Button saveButton = FindVisual<Button>(
            window,
            item => HasAutomationName(item, AppStrings.Save));
        Button logsButton = FindVisual<Button>(
            window,
            item => HasAutomationName(item, AppStrings.OpenLogs));
        TextBlock directoryText = FindVisual<TextBlock>(
            window,
            item => HasAutomationName(item, AppStrings.CurrentDirectory));
        TabControl tabs = FindVisual<TabControl>(window, static _ => true);

        AssertPositiveLayout(openButton);
        AssertPositiveLayout(reloadButton);
        AssertPositiveLayout(saveButton);
        AssertPositiveLayout(logsButton);
        AssertPositiveLayout(directoryText);
        AssertPositiveLayout(tabs);
        Assert.False(string.IsNullOrWhiteSpace(
            AutomationProperties.GetName(saveButton)));
        Assert.False(string.IsNullOrWhiteSpace(
            AutomationProperties.GetName(tabs)));

        Rect toolbarBounds = GetBoundsRelativeToWindow(openButton, window);
        toolbarBounds.Union(GetBoundsRelativeToWindow(reloadButton, window));
        toolbarBounds.Union(GetBoundsRelativeToWindow(saveButton, window));
        toolbarBounds.Union(GetBoundsRelativeToWindow(logsButton, window));
        Rect directoryBounds = GetBoundsRelativeToWindow(directoryText, window);
        Assert.False(toolbarBounds.IntersectsWith(directoryBounds));

        AssertPreviewFrame(window, AppStrings.Poster, 210, 315);
        AssertPreviewFrame(window, AppStrings.Fanart, 400, 225);

        window.Width = 1120;
        window.Height = 760;
        await PumpDispatcherAsync(window);
        window.UpdateLayout();
    }

    private static void AssertPositiveLayout(FrameworkElement element)
    {
        Assert.True(element.ActualWidth > 0);
        Assert.True(element.ActualHeight > 0);
    }

    private static void AssertPreviewFrame(
        MainWindow window,
        string automationName,
        double expectedWidth,
        double expectedHeight)
    {
        Image image = FindVisual<Image>(
            window,
            item => HasAutomationName(item, automationName));
        Border border = FindLogicalAncestor<Border>(image);
        Assert.Equal(expectedWidth, border.Width);
        Assert.Equal(expectedHeight, border.Height);
        Assert.InRange(
            border.ActualWidth,
            expectedWidth - 1,
            expectedWidth + 1);
        Assert.InRange(
            border.ActualHeight,
            expectedHeight - 1,
            expectedHeight + 1);
    }

    private static Rect GetBoundsRelativeToWindow(
        FrameworkElement element,
        Window window)
    {
        GeneralTransform transform = element.TransformToAncestor(window);
        return transform.TransformBounds(new Rect(element.RenderSize));
    }

    private static void AssertEpisodeNfo(
        string path,
        DateOnly expectedDate,
        int expectedEpisodeNumber)
    {
        XDocument episode = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        Assert.Equal("1", episode.Root?.Element("season")?.Value);
        Assert.Equal(
            expectedEpisodeNumber.ToString(
                System.Globalization.CultureInfo.InvariantCulture),
            episode.Root?.Element("episode")?.Value);
        Assert.Equal(
            expectedDate.ToString(
                "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture),
            episode.Root?.Element("aired")?.Value);
    }

    private static void AssertKeyBinding(
        MainWindow window,
        Key key,
        ModifierKeys modifiers,
        string commandPropertyName)
    {
        KeyBinding binding = Assert.Single(
            window.InputBindings.OfType<KeyBinding>(),
            item => item.Key == key && item.Modifiers == modifiers);
        Binding commandBinding = Assert.IsType<Binding>(
            BindingOperations.GetBindingBase(binding, InputBinding.CommandProperty));
        Assert.Equal(commandPropertyName, commandBinding.Path.Path);
    }

    private static void AssertToolbarBinding(
        IEnumerable<DependencyObject> descendants,
        string commandPropertyName,
        string expectedName)
    {
        Button button = Assert.Single(
            descendants.OfType<Button>(),
            item => HasAutomationName(item, expectedName));
        Binding commandBinding = Assert.IsType<Binding>(
            BindingOperations.GetBindingBase(button, Button.CommandProperty));
        Assert.Equal(commandPropertyName, commandBinding.Path.Path);
    }

    private static void AssertImageRegion(
        IEnumerable<DependencyObject> descendants,
        string automationName,
        double expectedWidth,
        double expectedHeight)
    {
        Image image = Assert.Single(
            descendants.OfType<Image>(),
            item => HasAutomationName(item, automationName));
        Border border = FindLogicalAncestor<Border>(image);
        Assert.Equal(expectedWidth, border.Width);
        Assert.Equal(expectedHeight, border.Height);
    }

    private static void SetBoundText(TextBox textBox, string value)
    {
        textBox.Text = value;
        BindingExpression binding = Assert.IsType<BindingExpression>(
            textBox.GetBindingExpression(TextBox.TextProperty));
        binding.UpdateSource();
    }

    private static void SetBoundDate(DatePicker datePicker, DateTime value)
    {
        datePicker.SelectedDate = value;
        BindingExpression binding = Assert.IsType<BindingExpression>(
            datePicker.GetBindingExpression(DatePicker.SelectedDateProperty));
        binding.UpdateSource();
    }

    private static void Click(Button button)
    {
        ICommand command = Assert.IsAssignableFrom<ICommand>(button.Command);
        Assert.True(command.CanExecute(button.CommandParameter));
        command.Execute(button.CommandParameter);
    }

    private static async Task PumpUntilAsync(
        Window window,
        Func<bool> condition,
        string failureMessage)
    {
        var elapsed = Stopwatch.StartNew();
        TimeSpan timeout = TimeSpan.FromSeconds(15);
        while (!condition())
        {
            if (elapsed.Elapsed >= timeout)
            {
                throw new Xunit.Sdk.XunitException(failureMessage);
            }

            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            await PumpDispatcherAsync(window);
            await Task.Delay(
                TimeSpan.FromMilliseconds(10),
                TestContext.Current.CancellationToken);
        }

        await PumpDispatcherAsync(window);
    }

    private static async Task PumpDispatcherAsync(Window window)
    {
        await window.Dispatcher.InvokeAsync(
            static () => { },
            DispatcherPriority.ApplicationIdle);
    }

    private static T FindVisual<T>(
        DependencyObject parent,
        Func<T, bool> predicate)
        where T : DependencyObject
    {
        return Assert.Single(
            GetVisualDescendants(parent).OfType<T>(),
            item => predicate(item));
    }

    private static bool HasAutomationName(
        DependencyObject item,
        string expectedName)
    {
        return string.Equals(
            AutomationProperties.GetName(item),
            expectedName,
            StringComparison.Ordinal);
    }

    private static T FindLogicalAncestor<T>(DependencyObject child)
        where T : DependencyObject
    {
        DependencyObject? current = LogicalTreeHelper.GetParent(child);
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = LogicalTreeHelper.GetParent(current);
        }

        throw new Xunit.Sdk.XunitException(
            $"A logical ancestor of type {typeof(T).Name} was not found.");
    }

    private static IEnumerable<DependencyObject> GetLogicalDescendants(
        DependencyObject parent)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(parent))
        {
            if (child is not DependencyObject dependencyObject)
            {
                continue;
            }

            yield return dependencyObject;
            foreach (DependencyObject descendant in GetLogicalDescendants(
                dependencyObject))
            {
                yield return descendant;
            }
        }
    }

    private static IEnumerable<DependencyObject> GetVisualDescendants(
        DependencyObject parent)
    {
        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int index = 0; index < childCount; index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (DependencyObject descendant in GetVisualDescendants(child))
            {
                yield return descendant;
            }
        }
    }

    private sealed class WorkflowDialogService : IAppDialogService
    {
        private readonly string concertDirectory;
        private readonly string externalPosterPath;

        public WorkflowDialogService(
            string concertDirectory,
            string externalPosterPath)
        {
            this.concertDirectory = concertDirectory;
            this.externalPosterPath = externalPosterPath;
        }

        public int ImageSelectionCount { get; private set; }

        public int RenumberConfirmationCount { get; private set; }

        public int UnsavedConfirmationCount { get; private set; }

        public EpisodeRenumberingPreview? RenumberingPreview { get; private set; }

        public string? SelectConcertDirectory(string? initialDirectory)
        {
            return concertDirectory;
        }

        public string? SelectImageFile(ImageAssetPurpose purpose)
        {
            Assert.Equal(ImageAssetPurpose.Poster, purpose);
            ImageSelectionCount++;
            return externalPosterPath;
        }

        public UnsavedChangesChoice ConfirmUnsavedChanges()
        {
            UnsavedConfirmationCount++;
            return UnsavedChangesChoice.Discard;
        }

        public bool ConfirmRequiredReloadDiscard() =>
            throw new Xunit.Sdk.XunitException(
                "A required-reload discard was not expected in this workflow.");

        public bool ConfirmImageDeletion(ImageAssetPurpose purpose) =>
            throw new Xunit.Sdk.XunitException(
                "Image deletion was not expected in this workflow.");

        public bool ConfirmNfoRebuild(string fileName) =>
            throw new Xunit.Sdk.XunitException(
                "NFO rebuild was not expected in this workflow.");

        public bool ConfirmRenumbering(EpisodeRenumberingPreview preview)
        {
            RenumberConfirmationCount++;
            RenumberingPreview = preview;
            return true;
        }

        public SaveRecoverySelection? SelectSaveRecovery(
            IReadOnlyList<SaveRecoveryOption> options) =>
            throw new Xunit.Sdk.XunitException(
                "Save recovery was not expected for a successful artificial save.");

        public bool ConfirmForceOverwrite(IReadOnlyList<string> itemNames) =>
            throw new Xunit.Sdk.XunitException(
                "Force overwrite was not expected in this workflow.");

        public void ShowMessage(string message, AppMessageKind kind) =>
            throw new Xunit.Sdk.XunitException(
                "No warning dialog was expected in this workflow.");
    }

    private sealed class StubApplicationLifecycleService :
        IApplicationLifecycleService
    {
        public int SaveCount { get; private set; }

        public Task<ApplicationStartupState> LoadAsync(
            CancellationToken cancellationToken) =>
            throw new Xunit.Sdk.XunitException(
                "The E2E test must not load real application settings.");

        public WindowPlacementCaptureResult Capture() =>
            throw new Xunit.Sdk.XunitException(
                "The E2E test must not capture real window placement.");

        public Task<ApplicationLifecycleSaveResult> SaveAsync(
            string? recentConcertDirectory,
            CancellationToken cancellationToken)
        {
            SaveCount++;
            return Task.FromResult(new ApplicationLifecycleSaveResult(
                ApplicationLifecycleSaveStatus.Persisted,
                WindowPlacementCaptureStatus.Captured,
                SettingsSaveStatus.Persisted,
                SettingsFailureStage.None,
                SettingsFailureCode.None,
                SettingsTemporaryFileCleanupStatus.NotRequired));
        }
    }

    private sealed class RejectingFileRevealService : IFileRevealService
    {
        public int CallCount { get; private set; }

        public Task<FileRevealResult> RevealAsync(
            string nfoFilePath,
            CancellationToken cancellationToken)
        {
            CallCount++;
            throw new Xunit.Sdk.XunitException(
                "The E2E workflow must not launch or reveal a real file.");
        }
    }

    private sealed class ArtificialConcertFixture : IDisposable
    {
        private const string DayOnePartOneFileName =
            "人工演唱会 DAY1 PART1.mkv";
        private const string DayOnePartTwoFileName =
            "人工演唱会 DAY1 PART2.strm";
        private const string UngroupedFileName = "人工演唱会 特典.mkv";
        private static readonly UTF8Encoding Utf8WithoutBom = new(
            encoderShouldEmitUTF8Identifier: false);
        private readonly IReadOnlyList<MediaState> mediaStates;

        private ArtificialConcertFixture(string baseDirectory)
        {
            BaseDirectory = baseDirectory;
            ConcertDirectory = Path.Combine(baseDirectory, "人工演唱会");
            Directory.CreateDirectory(ConcertDirectory);
            ExternalPosterPath = Path.Combine(baseDirectory, "明确选择海报.png");
            ManagedPosterPath = Path.Combine(ConcertDirectory, "poster.png");
            ShowNfoPath = Path.Combine(ConcertDirectory, "tvshow.nfo");
            DayOnePartOneNfoPath = Path.Combine(
                ConcertDirectory,
                Path.ChangeExtension(DayOnePartOneFileName, ".nfo"));
            DayOnePartTwoNfoPath = Path.Combine(
                ConcertDirectory,
                Path.ChangeExtension(DayOnePartTwoFileName, ".nfo"));
            UngroupedNfoPath = Path.Combine(
                ConcertDirectory,
                Path.ChangeExtension(UngroupedFileName, ".nfo"));

            string[] mediaPaths =
            [
                Path.Combine(ConcertDirectory, DayOnePartOneFileName),
                Path.Combine(ConcertDirectory, DayOnePartTwoFileName),
                Path.Combine(ConcertDirectory, UngroupedFileName),
            ];
            var capturedMedia = new List<MediaState>(mediaPaths.Length);
            for (int index = 0; index < mediaPaths.Length; index++)
            {
                using (File.Create(mediaPaths[index]))
                {
                }

                File.SetLastWriteTimeUtc(
                    mediaPaths[index],
                    new DateTime(2024, 1, 2, 3, 4 + index, 5, DateTimeKind.Utc));
                var file = new FileInfo(mediaPaths[index]);
                capturedMedia.Add(new MediaState(
                    mediaPaths[index],
                    file.Length,
                    file.LastWriteTimeUtc));
            }

            mediaStates = capturedMedia.AsReadOnly();
            WriteArtificialNfo();
            WritePng(ManagedPosterPath, Colors.DarkRed);
            WritePng(ExternalPosterPath, Colors.ForestGreen);
        }

        public string BaseDirectory { get; }

        public string ConcertDirectory { get; }

        public string ExternalPosterPath { get; }

        public string ManagedPosterPath { get; }

        public string ShowNfoPath { get; }

        public string DayOnePartOneNfoPath { get; }

        public string DayOnePartTwoNfoPath { get; }

        public string UngroupedNfoPath { get; }

        public static ArtificialConcertFixture Create()
        {
            string parent = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.App.Tests");
            Directory.CreateDirectory(parent);
            string baseDirectory = Path.Combine(
                parent,
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(baseDirectory);
            return new ArtificialConcertFixture(baseDirectory);
        }

        public void AssertMediaUnchanged()
        {
            foreach (MediaState expected in mediaStates)
            {
                var actual = new FileInfo(expected.Path);
                actual.Refresh();
                Assert.True(actual.Exists);
                Assert.Equal(0, actual.Length);
                Assert.Equal(expected.Length, actual.Length);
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
                Directory.Delete(resolvedBase, recursive: true);
            }
        }

        private void WriteArtificialNfo()
        {
            File.WriteAllText(
                ShowNfoPath,
                """
                <?xml version="1.0" encoding="utf-8"?>
                <tvshow>
                  <title>初始人工演唱会</title>
                  <year>2020</year>
                  <plot>初始简介</plot>
                  <genre source="manual">Rock</genre>
                </tvshow>
                """,
                Utf8WithoutBom);
            File.WriteAllText(
                DayOnePartOneNfoPath,
                """
                <?xml version="1.0" encoding="utf-8"?>
                <episodedetails>
                  <title>第一部分</title>
                  <aired>2024-06-01</aired>
                  <season>2</season>
                  <episode>5</episode>
                  <custom>preserve-me</custom>
                </episodedetails>
                """,
                Utf8WithoutBom);
            File.WriteAllText(
                DayOnePartTwoNfoPath,
                """
                <?xml version="1.0" encoding="utf-8"?>
                <episodedetails>
                  <title>第二部分</title>
                  <aired>2024-06-02</aired>
                  <season>2</season>
                  <episode>6</episode>
                </episodedetails>
                """,
                Utf8WithoutBom);
        }

        private static void WritePng(string path, Color color)
        {
            const int width = 8;
            const int height = 6;
            const int bytesPerPixel = 4;
            int stride = width * bytesPerPixel;
            var pixels = new byte[stride * height];
            for (int offset = 0; offset < pixels.Length; offset += bytesPerPixel)
            {
                pixels[offset] = color.B;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.R;
                pixels[offset + 3] = color.A;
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
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using FileStream stream = new(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);
            encoder.Save(stream);
            stream.Flush(flushToDisk: true);
        }

        private sealed record MediaState(
            string Path,
            long Length,
            DateTime LastWriteTimeUtc);
    }
}

#pragma warning restore WPF0001
