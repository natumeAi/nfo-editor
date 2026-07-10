using System.Security;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Scanning;

namespace LiveNfoEditor.Infrastructure.FileSystem;

public sealed class ConcertFolderScanner : IConcertFolderScanner
{
    private readonly IConcertFolderFileSystem fileSystem;
    private readonly IFilenameParser filenameParser;

    public ConcertFolderScanner(
        IConcertFolderFileSystem fileSystem,
        IFilenameParser filenameParser)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(filenameParser);

        this.fileSystem = fileSystem;
        this.filenameParser = filenameParser;
    }

    public async Task<ConcertFolderScanResult> ScanAsync(
        string concertDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertDirectory);

        if (cancellationToken.IsCancellationRequested)
        {
            return ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.Canceled);
        }

        try
        {
            return await Task.Run(
                () => ScanCore(concertDirectory, cancellationToken),
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.Canceled);
        }
        catch (DirectoryNotFoundException)
        {
            return ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.DirectoryNotFound);
        }
        catch (FileNotFoundException)
        {
            return ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.DirectoryNotFound);
        }
        catch (UnauthorizedAccessException)
        {
            return CreateAccessFailure();
        }
        catch (SecurityException)
        {
            return CreateAccessFailure();
        }
        catch (IOException)
        {
            return CreateAccessFailure();
        }
        catch (ArgumentException)
        {
            return CreateAccessFailure();
        }
        catch (NotSupportedException)
        {
            return CreateAccessFailure();
        }
    }

    private ConcertFolderScanResult ScanCore(
        string concertDirectory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string normalizedDirectory = NormalizeDirectoryPath(concertDirectory);

        ConcertFolderPathKind pathKind = fileSystem.GetPathKind(normalizedDirectory);
        if (pathKind == ConcertFolderPathKind.Missing)
        {
            return ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.DirectoryNotFound);
        }

        if (pathKind == ConcertFolderPathKind.NotDirectory)
        {
            return ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.PathIsNotDirectory);
        }

        if (pathKind != ConcertFolderPathKind.Directory)
        {
            return CreateAccessFailure();
        }

        var scannedEpisodeFiles = new List<ScannedEpisodeFile>();
        foreach (string fileName in fileSystem.EnumerateFileNames(
            normalizedDirectory,
            cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!HasSupportedMediaExtension(fileName))
            {
                continue;
            }

            scannedEpisodeFiles.Add(CreateEpisodeFile(normalizedDirectory, fileName));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var session = new ConcertEditSession(
            normalizedDirectory,
            new ShowMetadata(new DirectoryInfo(normalizedDirectory).Name),
            scannedEpisodeFiles.Select(static item => item.Episode));

        Dictionary<EpisodeMetadata, ScannedEpisodeFile> filesByEpisode =
            scannedEpisodeFiles.ToDictionary(static item => item.Episode);
        ScannedEpisodeFile[] orderedEpisodeFiles = session.Episodes
            .Select(episode => filesByEpisode[episode])
            .ToArray();

        return ConcertFolderScanResult.CreateSuccess(session, orderedEpisodeFiles);
    }

    private ScannedEpisodeFile CreateEpisodeFile(string concertDirectory, string fileName)
    {
        string mediaFilePath = GetValidatedDirectChildPath(concertDirectory, fileName);
        string? nfoFileName = Path.ChangeExtension(fileName, ".nfo");
        if (string.IsNullOrWhiteSpace(nfoFileName))
        {
            throw new IOException("The NFO filename could not be derived.");
        }

        string nfoFilePath = GetValidatedDirectChildPath(concertDirectory, nfoFileName);
        var episode = new EpisodeMetadata(filenameParser.Parse(fileName));
        return new ScannedEpisodeFile(episode, mediaFilePath, nfoFilePath);
    }

    private static bool HasSupportedMediaExtension(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        return string.Equals(extension, ".mkv", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".strm", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetValidatedDirectChildPath(
        string concertDirectory,
        string fileName)
    {
        string derivedPath = Path.GetFullPath(Path.Combine(concertDirectory, fileName));
        string? parentDirectory = Path.GetDirectoryName(derivedPath);
        if (parentDirectory is null
            || !string.Equals(
                NormalizeDirectoryPath(parentDirectory),
                concertDirectory,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("A directory entry resolved outside the concert directory.");
        }

        return derivedPath;
    }

    private static string NormalizeDirectoryPath(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static ConcertFolderScanResult CreateAccessFailure()
    {
        return ConcertFolderScanResult.CreateFailure(
            ConcertFolderScanStatus.DirectoryAccessFailed);
    }
}
