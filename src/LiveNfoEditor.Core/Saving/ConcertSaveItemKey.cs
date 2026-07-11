using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public readonly record struct ConcertSaveItemKey
{
    public ConcertSaveItemKey(ConcertSaveItemKind kind, int index = 0)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (index < 0 || kind != ConcertSaveItemKind.EpisodeNfo && index != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        Kind = kind;
        Index = index;
    }

    public ConcertSaveItemKind Kind { get; }

    public int Index { get; }

    public static ConcertSaveItemKey FromNfo(NfoSaveItemKey itemKey)
    {
        return itemKey.DocumentKind switch
        {
            NfoDocumentKind.Show => new ConcertSaveItemKey(
                ConcertSaveItemKind.ShowNfo),
            NfoDocumentKind.Episode => new ConcertSaveItemKey(
                ConcertSaveItemKind.EpisodeNfo,
                itemKey.Index),
            _ => throw new ArgumentOutOfRangeException(nameof(itemKey)),
        };
    }

    public static ConcertSaveItemKey FromImage(ImageAssetPurpose purpose)
    {
        return purpose switch
        {
            ImageAssetPurpose.Poster => new ConcertSaveItemKey(
                ConcertSaveItemKind.Poster),
            ImageAssetPurpose.Fanart => new ConcertSaveItemKey(
                ConcertSaveItemKind.Fanart),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
        };
    }

    internal NfoSaveItemKey ToNfo()
    {
        return Kind switch
        {
            ConcertSaveItemKind.ShowNfo => new NfoSaveItemKey(
                NfoDocumentKind.Show,
                index: 0),
            ConcertSaveItemKind.EpisodeNfo => new NfoSaveItemKey(
                NfoDocumentKind.Episode,
                Index),
            _ => throw new InvalidOperationException(
                "Only an NFO concert item has an NFO item key."),
        };
    }

    internal ImageAssetPurpose ToImagePurpose()
    {
        return Kind switch
        {
            ConcertSaveItemKind.Poster => ImageAssetPurpose.Poster,
            ConcertSaveItemKind.Fanart => ImageAssetPurpose.Fanart,
            _ => throw new InvalidOperationException(
                "Only an image concert item has an image purpose."),
        };
    }
}
