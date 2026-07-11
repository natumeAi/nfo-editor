using System.Text;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class NfoDocumentChangeIntegrationTests
{
    [Fact]
    public async Task CandidateGenerationDoesNotModifyOrAddRealFiles()
    {
        using var directory = new TemporaryDirectory();
        const string xml = "<tvshow><title>Old</title><year>2024</year></tvshow>\n";
        byte[] originalBytes = Encoding.UTF8.GetBytes(xml);
        string filePath = directory.WriteFile("tvshow.nfo", originalBytes);
        string[] originalEntries = Directory.GetFileSystemEntries(directory.RootPath);
        var service = new NfoDocumentService(new SystemNfoFileSystem());
        var update = new ShowNfoUpdate(
            NfoFieldEdit.Set("New"),
            NfoFieldEdit.Set(2025),
            NfoFieldEdit.Unchanged<string>());

        NfoDocumentChangeResult result =
            await service.CreateShowUpdateCandidateAsync(
                filePath,
                update,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(NfoDocumentChangeStatus.Updated, result.Status);
        Assert.True(result.HasChanges);
        Assert.False(result.CandidateContent.IsEmpty);
        Assert.NotNull(result.CandidateFormat);
        Assert.Equal(
            originalBytes,
            await File.ReadAllBytesAsync(
                filePath,
                TestContext.Current.CancellationToken));
        Assert.Equal(originalEntries, Directory.GetFileSystemEntries(directory.RootPath));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
        }

        public string RootPath { get; }

        public string WriteFile(string fileName, byte[] content)
        {
            string filePath = Path.Combine(RootPath, fileName);
            File.WriteAllBytes(filePath, content);
            return filePath;
        }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
