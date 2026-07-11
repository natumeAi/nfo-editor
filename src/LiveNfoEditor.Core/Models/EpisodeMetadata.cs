using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Models;

public sealed class EpisodeMetadata
{
    public EpisodeMetadata(EpisodeFilenameParseResult filenameInfo)
        : this(filenameInfo, GetDefaultTitle(filenameInfo))
    {
    }

    public EpisodeMetadata(
        EpisodeFilenameParseResult filenameInfo,
        string title,
        DateOnly? airedDate = null)
    {
        ArgumentNullException.ThrowIfNull(filenameInfo);
        ArgumentNullException.ThrowIfNull(title);

        FilenameInfo = filenameInfo;
        Title = title;
        AiredDate = airedDate;
    }

    public EpisodeFilenameParseResult FilenameInfo { get; }

    public string VideoFileName => FilenameInfo.FileName;

    public string Title { get; set; }

    public int? SeasonNumber { get; set; }

    public int? EpisodeNumber { get; set; }

    public string? Plot { get; set; }

    public DateOnly? AiredDate { get; private set; }

    public void SetUngroupedAiredDate(DateOnly? airedDate)
    {
        if (FilenameInfo.IsGrouped)
        {
            throw new InvalidOperationException(
                "A grouped episode's date must be edited through its DAY group.");
        }

        AiredDate = airedDate;
    }

    internal void SetDayGroupAiredDate(DateOnly? airedDate)
    {
        AiredDate = airedDate;
    }

    private static string GetDefaultTitle(EpisodeFilenameParseResult filenameInfo)
    {
        ArgumentNullException.ThrowIfNull(filenameInfo);

        return Path.GetFileNameWithoutExtension(filenameInfo.FileName);
    }
}
