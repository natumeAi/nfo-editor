namespace LiveNfoEditor.App.SystemIntegration;

public interface IFileRevealService
{
    Task<FileRevealResult> RevealAsync(
        string nfoFilePath,
        CancellationToken cancellationToken);
}

public enum FileRevealStatus
{
    Revealed,
    InvalidNfoPath,
    WindowsDirectoryUnavailable,
    LaunchFailed,
    Canceled,
}

public sealed class FileRevealResult
{
    private FileRevealResult(FileRevealStatus status)
    {
        Status = status;
    }

    public FileRevealStatus Status { get; }

    public bool IsRevealed => Status == FileRevealStatus.Revealed;

    public static FileRevealResult Create(FileRevealStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new FileRevealResult(status);
    }
}
