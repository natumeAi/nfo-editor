using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public interface INfoSaveProblemMapper
{
    IReadOnlyList<NfoSaveProblem> MapPreflight(
        NfoSaveItemKey itemKey,
        NfoSaveRequest request,
        NfoSavePreflightResult preflight);

    IReadOnlyList<NfoSaveProblem> MapSaveResult(
        NfoSaveItemKey itemKey,
        NfoSaveResult result);

    NfoSaveProblem CreateNotAttempted(
        NfoSaveItemKey itemKey,
        bool retryAvailable);
}
