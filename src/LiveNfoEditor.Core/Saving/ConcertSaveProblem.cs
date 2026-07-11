using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSaveProblem
{
    public ConcertSaveProblem(
        ConcertSaveProblemCode code,
        ConcertSaveProblemScope scope,
        ConcertSaveItemKey? itemKey = null,
        IEnumerable<ConcertSaveRecoveryAction>? recoveryActions = null)
    {
        if (!Enum.IsDefined(code))
        {
            throw new ArgumentOutOfRangeException(nameof(code));
        }

        if (!Enum.IsDefined(scope))
        {
            throw new ArgumentOutOfRangeException(nameof(scope));
        }

        if (scope == ConcertSaveProblemScope.Item != itemKey.HasValue)
        {
            throw new ArgumentException(
                "An item problem requires an item key and a batch problem forbids one.",
                nameof(itemKey));
        }

        ConcertSaveRecoveryAction[] actionSnapshot = [.. recoveryActions ?? []];
        if (actionSnapshot.Any(static action => !Enum.IsDefined(action)))
        {
            throw new ArgumentOutOfRangeException(nameof(recoveryActions));
        }

        Code = code;
        Scope = scope;
        ItemKey = itemKey;
        RecoveryActions = actionSnapshot.Length == 0
            ? ReadOnlyCollection<ConcertSaveRecoveryAction>.Empty
            : Array.AsReadOnly(actionSnapshot);
    }

    public ConcertSaveProblemCode Code { get; }

    public ConcertSaveProblemScope Scope { get; }

    public ConcertSaveItemKey? ItemKey { get; }

    public IReadOnlyList<ConcertSaveRecoveryAction> RecoveryActions { get; }
}
