using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public readonly record struct NfoSaveItemKey
{
    public NfoSaveItemKey(NfoDocumentKind documentKind, int index)
    {
        if (!Enum.IsDefined(documentKind))
        {
            throw new ArgumentOutOfRangeException(nameof(documentKind));
        }

        if (index < 0 || documentKind == NfoDocumentKind.Show && index != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        DocumentKind = documentKind;
        Index = index;
    }

    public NfoDocumentKind DocumentKind { get; }

    public int Index { get; }
}
