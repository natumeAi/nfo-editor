using System.Security;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoFileConflictDetector : INfoFileConflictDetector
{
    private readonly INfoFileSystem fileSystem;
    private readonly INfoFileMetadataProvider metadataProvider;

    public NfoFileConflictDetector(
        INfoFileSystem fileSystem,
        INfoFileMetadataProvider metadataProvider)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(metadataProvider);

        this.fileSystem = fileSystem;
        this.metadataProvider = metadataProvider;
    }

    public async Task<NfoFileConflictResult> CheckAsync(
        string nfoFilePath,
        NfoFileSnapshot expectedSnapshot,
        CancellationToken cancellationToken)
    {
        ValidateNfoPath(nfoFilePath);
        ArgumentNullException.ThrowIfNull(expectedSnapshot);

        if (cancellationToken.IsCancellationRequested)
        {
            return CreateCanceledResult();
        }

        try
        {
            NfoFileMetadata? metadata = await metadataProvider.GetMetadataAsync(
                nfoFilePath,
                cancellationToken).ConfigureAwait(false);
            if (!expectedSnapshot.Exists)
            {
                return metadata is null
                    ? new NfoFileConflictResult(
                        NfoFileConflictStatus.Unchanged,
                        NfoTargetState.Missing,
                        NfoFileSnapshot.Missing)
                    : new NfoFileConflictResult(
                        NfoFileConflictStatus.TargetCreated,
                        NfoTargetState.Existing);
            }

            if (metadata is null)
            {
                return CreateDeletedResult();
            }

            NfoFileContent? fileContent = await fileSystem.ReadFileAsync(
                nfoFilePath,
                cancellationToken).ConfigureAwait(false);
            if (fileContent is null)
            {
                return CreateDeletedResult();
            }

            NfoFileSnapshot actualSnapshot = NfoSnapshotFactory.Create(fileContent);
            NfoFileMetadata? verifiedMetadata =
                await metadataProvider.GetMetadataAsync(
                    nfoFilePath,
                    cancellationToken).ConfigureAwait(false);
            if (verifiedMetadata is null)
            {
                return CreateDeletedResult();
            }

            NfoFileConflictStatus status = GetChangedStatus(
                expectedSnapshot,
                metadata,
                verifiedMetadata,
                actualSnapshot);
            return new NfoFileConflictResult(
                status,
                NfoTargetState.Existing,
                actualSnapshot);
        }
        catch (OperationCanceledException)
        {
            return CreateCanceledResult();
        }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            return new NfoFileConflictResult(
                NfoFileConflictStatus.AccessFailed,
                NfoTargetState.Unknown);
        }
    }

    private static NfoFileConflictStatus GetChangedStatus(
        NfoFileSnapshot expectedSnapshot,
        NfoFileMetadata initialMetadata,
        NfoFileMetadata verifiedMetadata,
        NfoFileSnapshot actualSnapshot)
    {
        if (initialMetadata.Length != expectedSnapshot.Length
            || verifiedMetadata.Length != expectedSnapshot.Length
            || actualSnapshot.Length != expectedSnapshot.Length)
        {
            return NfoFileConflictStatus.LengthChanged;
        }

        if (initialMetadata.LastWriteTimeUtc != expectedSnapshot.LastWriteTimeUtc
            || verifiedMetadata.LastWriteTimeUtc != expectedSnapshot.LastWriteTimeUtc
            || actualSnapshot.LastWriteTimeUtc != expectedSnapshot.LastWriteTimeUtc)
        {
            return NfoFileConflictStatus.LastWriteTimeChanged;
        }

        return string.Equals(
            actualSnapshot.Sha256Hash,
            expectedSnapshot.Sha256Hash,
            StringComparison.Ordinal)
            ? NfoFileConflictStatus.Unchanged
            : NfoFileConflictStatus.ContentChanged;
    }

    private static NfoFileConflictResult CreateDeletedResult()
    {
        return new NfoFileConflictResult(
            NfoFileConflictStatus.TargetDeleted,
            NfoTargetState.Missing,
            NfoFileSnapshot.Missing);
    }

    private static NfoFileConflictResult CreateCanceledResult()
    {
        return new NfoFileConflictResult(
            NfoFileConflictStatus.Canceled,
            NfoTargetState.Unknown);
    }

    private static bool IsFileSystemException(Exception exception)
    {
        return exception is UnauthorizedAccessException or
            SecurityException or
            IOException or
            ArgumentException or
            NotSupportedException;
    }

    private static void ValidateNfoPath(string nfoFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nfoFilePath);
        if (!string.Equals(
            Path.GetExtension(nfoFilePath),
            ".nfo",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Only an NFO file can be checked for an external conflict.",
                nameof(nfoFilePath));
        }
    }
}
