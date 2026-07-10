namespace LiveNfoEditor.Core.Nfo;

public interface INfoSaveRequestValidator
{
    NfoSavePreflightResult Validate(NfoSaveRequest request);
}
