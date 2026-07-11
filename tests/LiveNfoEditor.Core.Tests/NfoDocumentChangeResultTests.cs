using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Tests;

public sealed class NfoDocumentChangeResultTests
{
    [Theory]
    [InlineData(NfoDocumentChangeStatus.Created, true)]
    [InlineData(NfoDocumentChangeStatus.Updated, true)]
    [InlineData(NfoDocumentChangeStatus.Unchanged, false)]
    public void SuccessResultSnapshotsContentWarningsAndFormat(
        NfoDocumentChangeStatus status,
        bool expectedHasChanges)
    {
        byte[] content = [1, 2, 3];
        var format = new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.Lf);
        var warning = new NfoLoadWarning(
            NfoLoadWarningCode.DuplicateManagedElement,
            "title",
            OccurrenceCount: 2);
        var warnings = new List<NfoLoadWarning> { warning };
        NfoFileSnapshot snapshot = NfoFileSnapshot.CreateExisting(
            length: 3,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));

        NfoDocumentChangeResult result = NfoDocumentChangeResult.CreateSuccess(
            status,
            content,
            format,
            warnings,
            snapshot);
        content[0] = 9;
        warnings.Clear();

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedHasChanges, result.HasChanges);
        Assert.Equal(status, result.Status);
        Assert.Equal([1, 2, 3], result.CandidateContent.ToArray());
        Assert.Same(format, result.CandidateFormat);
        Assert.Same(snapshot, result.SourceSnapshot);
        Assert.Equal(warning, Assert.Single(result.Warnings));
    }

    [Theory]
    [InlineData(NfoDocumentChangeStatus.Missing)]
    [InlineData(NfoDocumentChangeStatus.MalformedXml)]
    [InlineData(NfoDocumentChangeStatus.UnexpectedRootElement)]
    [InlineData(NfoDocumentChangeStatus.NamespaceNotSupported)]
    [InlineData(NfoDocumentChangeStatus.UnsupportedEncoding)]
    [InlineData(NfoDocumentChangeStatus.InvalidMetadata)]
    [InlineData(NfoDocumentChangeStatus.AccessFailed)]
    [InlineData(NfoDocumentChangeStatus.Canceled)]
    public void FailureResultHasNoCandidateDetails(NfoDocumentChangeStatus status)
    {
        NfoDocumentChangeResult result =
            NfoDocumentChangeResult.CreateFailure(status);

        Assert.False(result.IsSuccess);
        Assert.False(result.HasChanges);
        Assert.Equal(status, result.Status);
        Assert.True(result.CandidateContent.IsEmpty);
        Assert.Null(result.CandidateFormat);
        Assert.Null(result.SourceSnapshot);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FactoriesRejectMismatchedStatuses(bool useSuccessFactory)
    {
        var format = new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.Lf);

        Action create = useSuccessFactory
            ? () => NfoDocumentChangeResult.CreateSuccess(
                NfoDocumentChangeStatus.Missing,
                new byte[] { 1 },
                format)
            : () => NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.Created);

        Assert.Throws<ArgumentException>(create);
    }

    [Theory]
    [InlineData(NfoFieldEditKind.Unchanged)]
    [InlineData(NfoFieldEditKind.Clear)]
    [InlineData(NfoFieldEditKind.Set)]
    public void FieldEditFactoriesExposeOnlySetValues(NfoFieldEditKind kind)
    {
        NfoFieldEdit<string> edit = kind switch
        {
            NfoFieldEditKind.Unchanged => NfoFieldEdit.Unchanged<string>(),
            NfoFieldEditKind.Clear => NfoFieldEdit.Clear<string>(),
            NfoFieldEditKind.Set => NfoFieldEdit.Set("value"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        Assert.Equal(kind, edit.Kind);
        if (kind == NfoFieldEditKind.Set)
        {
            Assert.Equal("value", edit.Value);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => edit.Value);
        }
    }

    [Fact]
    public void SetFieldEditRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => NfoFieldEdit.Set<string>(null!));
    }
}
