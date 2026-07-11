using System.Security.Cryptography;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

internal sealed class TemporaryImageDirectory : IDisposable
{
    public TemporaryImageDirectory()
    {
        RootPath = Path.Combine(
            Path.GetTempPath(),
            "LiveNfoEditor.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(RootPath);
    }

    public string RootPath { get; }

    public string GetPath(string fileName)
    {
        return Path.Combine(RootPath, fileName);
    }

    public ImageFileSnapshot GetSnapshot(string fileName)
    {
        string filePath = GetPath(fileName);
        var info = new FileInfo(filePath);
        return ImageFileSnapshot.CreateExisting(
            info.Length,
            info.LastWriteTimeUtc,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filePath))));
    }

    public void Dispose()
    {
        if (Directory.Exists(RootPath))
        {
            foreach (string filePath in Directory.EnumerateFiles(
                RootPath,
                "*",
                SearchOption.AllDirectories))
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
            }

            Directory.Delete(RootPath, recursive: true);
        }
    }
}
