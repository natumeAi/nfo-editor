using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSaveProblem
{
    public NfoSaveProblem(
        NfoSaveProblemCode code,
        NfoSaveProblemScope scope,
        NfoSaveItemKey? itemKey = null,
        IEnumerable<NfoSaveRecoveryAction>? recoveryActions = null)
    {
        if (!Enum.IsDefined(code))
        {
            throw new ArgumentOutOfRangeException(nameof(code));
        }

        if (!Enum.IsDefined(scope))
        {
            throw new ArgumentOutOfRangeException(nameof(scope));
        }

        if (scope == NfoSaveProblemScope.Item != itemKey.HasValue)
        {
            throw new ArgumentException(
                "An item problem requires an item key and a batch problem forbids one.",
                nameof(itemKey));
        }

        NfoSaveRecoveryAction[] actionSnapshot = [.. recoveryActions ?? []];
        if (actionSnapshot.Any(static action => !Enum.IsDefined(action)))
        {
            throw new ArgumentOutOfRangeException(nameof(recoveryActions));
        }

        Code = code;
        Scope = scope;
        ItemKey = itemKey;
        RecoveryActions = actionSnapshot.Length == 0
            ? ReadOnlyCollection<NfoSaveRecoveryAction>.Empty
            : Array.AsReadOnly(actionSnapshot);
    }

    public NfoSaveProblemCode Code { get; }

    public NfoSaveProblemScope Scope { get; }

    public NfoSaveItemKey? ItemKey { get; }

    public IReadOnlyList<NfoSaveRecoveryAction> RecoveryActions { get; }
}
