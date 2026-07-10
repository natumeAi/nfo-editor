namespace LiveNfoEditor.Core.Parsing;

public interface IFilenameParser
{
    EpisodeFilenameParseResult Parse(string fileName);
}
