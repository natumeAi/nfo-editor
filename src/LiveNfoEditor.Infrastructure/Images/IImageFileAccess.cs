namespace LiveNfoEditor.Infrastructure.Images;

internal interface IImageFileAccess
{
    Stream OpenRead(string filePath);
}
