using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class LogPathRedactorTests
{
    [Fact]
    public void ConcertRootTakesPriorityOverUserProfile()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"C:\Users\ArtificialUser\Concerts\Private Show\episode.nfo",
            @"c:\users\artificialuser\concerts\private show\");

        Assert.Equal(RedactedLogPathScope.ConcertRoot, result.Scope);
        Assert.Equal("episode.nfo", result.FileName);
    }

    [Fact]
    public void ConcertRootMatchUsesDirectoryBoundaries()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"D:\Concerts\Root2\episode.nfo",
            @"D:\Concerts\Root");

        Assert.Equal(RedactedLogPathScope.LocalAbsolute, result.Scope);
        Assert.Equal("episode.nfo", result.FileName);
    }

    [Fact]
    public void ConcertRootMatchIsCaseInsensitiveAndAcceptsTrailingSeparators()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactDirectoryPath(
            @"D:\CONCERTS\ROOT\DAY1\",
            @"d:\concerts\root\");

        Assert.Equal(RedactedLogPathScope.ConcertRoot, result.Scope);
        Assert.Null(result.FileName);
    }

    [Fact]
    public void UserProfileIsRedactedWithoutRetainingParentSegments()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"c:\users\ARTIFICIALUSER\Pictures\poster.jpg",
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.UserProfile, result.Scope);
        Assert.Equal("poster.jpg", result.FileName);
        Assert.DoesNotContain("ArtificialUser", result.FileName!);
        Assert.DoesNotContain("Pictures", result.FileName!);
    }

    [Theory]
    [InlineData(
        @"D:\Concerts\Private Show",
        @"D:\Concerts\Private Show\",
        RedactedLogPathScope.ConcertRoot)]
    [InlineData(
        @"C:\Users\ArtificialUser",
        null,
        RedactedLogPathScope.UserProfile)]
    public void ProtectedRootItselfDoesNotBecomeAFileName(
        string path,
        string? concertRootPath,
        RedactedLogPathScope expectedScope)
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(path, concertRootPath);

        Assert.Equal(expectedScope, result.Scope);
        Assert.Null(result.FileName);
    }

    [Theory]
    [InlineData(@"\\private-server\private-share\Show\episode.nfo")]
    [InlineData(@"\\?\UNC\private-server\private-share\Show\episode.nfo")]
    public void UncServerAndShareAreFullyHidden(string path)
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            path,
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.Unc, result.Scope);
        Assert.Equal("episode.nfo", result.FileName);
        string observableValue = string.Concat(result.Scope, "|", result.FileName);
        Assert.DoesNotContain("private-server", observableValue);
        Assert.DoesNotContain("private-share", observableValue);
    }

    [Fact]
    public void UncShareRootDoesNotExposeTheShareAsAFileName()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"\\private-server\private-share",
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.Unc, result.Scope);
        Assert.Null(result.FileName);
    }

    [Fact]
    public void FullyQualifiedDrivePathUsesLocalAbsoluteScope()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"E:\Media\Artificial Concert\episode.nfo",
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.LocalAbsolute, result.Scope);
        Assert.Equal("episode.nfo", result.FileName);
    }

    [Fact]
    public void RelativePathUsesOtherScopeAndOnlyRetainsItsFileName()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"relative\private-folder\episode.nfo",
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.Other, result.Scope);
        Assert.Equal("episode.nfo", result.FileName);
    }

    [Theory]
    [InlineData(@"D:\Concerts\Root\episode.nfo", @"D:\Concerts\Root")]
    [InlineData(@"C:\Users\ArtificialUser\poster.jpg", null)]
    [InlineData(@"\\private-server\private-share\episode.nfo", null)]
    [InlineData(@"relative\episode.nfo", null)]
    public void DirectoryRedactionNeverRetainsAFileName(
        string path,
        string? concertRootPath)
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactDirectoryPath(
            path,
            concertRootPath);

        Assert.Null(result.FileName);
    }

    [Fact]
    public void InvalidFileNameCharactersAreNotRetained()
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            @"D:\Concerts\episode?.nfo",
            concertRootPath: null);

        Assert.Null(result.FileName);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyOrUnknownPathProducesOtherScopeWithoutAFileName(string? path)
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            path!,
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.Other, result.Scope);
        Assert.Null(result.FileName);
    }

    [Theory]
    [InlineData("https://sample.invalid/private-token")]
    [InlineData("strm://sample.invalid/private-token")]
    public void NonFileUriNeverRetainsAPathSegment(string value)
    {
        var redactor = CreateRedactor(@"C:\Users\ArtificialUser");

        RedactedLogPath result = redactor.RedactFilePath(
            value,
            concertRootPath: null);

        Assert.Equal(RedactedLogPathScope.Other, result.Scope);
        Assert.Null(result.FileName);
    }

    [Fact]
    public void ConstructionDoesNotReadEnvironmentPaths()
    {
        var environmentPaths = new RecordingAppEnvironmentPaths(
            @"C:\Users\ArtificialUser");

        _ = new LogPathRedactor(environmentPaths);

        Assert.Equal(0, environmentPaths.TotalReads);
    }

    [Fact]
    public void RedactionOnlyReadsTheUserProfileEnvironmentPath()
    {
        var environmentPaths = new RecordingAppEnvironmentPaths(
            @"C:\Users\ArtificialUser",
            throwOnUnexpectedAccess: true);
        var redactor = new LogPathRedactor(environmentPaths);

        _ = redactor.RedactFilePath(
            @"D:\Concerts\episode.nfo",
            concertRootPath: null);

        Assert.Equal(0, environmentPaths.ApplicationBaseDirectoryReads);
        Assert.Equal(0, environmentPaths.TemporaryDirectoryReads);
        Assert.Equal(1, environmentPaths.UserProfileDirectoryReads);
        Assert.Equal(0, environmentPaths.WindowsDirectoryReads);
    }

    private static LogPathRedactor CreateRedactor(string userProfileDirectory)
    {
        return new LogPathRedactor(
            new RecordingAppEnvironmentPaths(userProfileDirectory));
    }

    private sealed class RecordingAppEnvironmentPaths : IAppEnvironmentPaths
    {
        private readonly string userProfileDirectory;
        private readonly bool throwOnUnexpectedAccess;

        public RecordingAppEnvironmentPaths(
            string userProfileDirectory,
            bool throwOnUnexpectedAccess = false)
        {
            this.userProfileDirectory = userProfileDirectory;
            this.throwOnUnexpectedAccess = throwOnUnexpectedAccess;
        }

        public int ApplicationBaseDirectoryReads { get; private set; }

        public int TemporaryDirectoryReads { get; private set; }

        public int UserProfileDirectoryReads { get; private set; }

        public int WindowsDirectoryReads { get; private set; }

        public int TotalReads =>
            ApplicationBaseDirectoryReads
            + TemporaryDirectoryReads
            + UserProfileDirectoryReads
            + WindowsDirectoryReads;

        public string ApplicationBaseDirectory
        {
            get
            {
                ApplicationBaseDirectoryReads++;
                ThrowIfUnexpected();
                return @"G:\Portable\LiveNfoEditor";
            }
        }

        public string TemporaryDirectory
        {
            get
            {
                TemporaryDirectoryReads++;
                ThrowIfUnexpected();
                return @"T:\SystemTemp";
            }
        }

        public string UserProfileDirectory
        {
            get
            {
                UserProfileDirectoryReads++;
                return userProfileDirectory;
            }
        }

        public string WindowsDirectory
        {
            get
            {
                WindowsDirectoryReads++;
                ThrowIfUnexpected();
                return @"C:\Windows";
            }
        }

        private void ThrowIfUnexpected()
        {
            if (throwOnUnexpectedAccess)
            {
                throw new InvalidOperationException(
                    "An unrelated environment path was accessed.");
            }
        }
    }
}
