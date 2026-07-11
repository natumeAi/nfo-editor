namespace LiveNfoEditor.Core.Portability;

public interface ILogPathRedactor
{
    RedactedLogPath RedactDirectoryPath(
        string path,
        string? concertRootPath);

    RedactedLogPath RedactFilePath(
        string path,
        string? concertRootPath);
}
