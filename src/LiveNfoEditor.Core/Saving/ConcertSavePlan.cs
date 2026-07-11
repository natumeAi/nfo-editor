using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSavePlan
{
    internal ConcertSavePlan(
        Guid planId,
        NfoSavePlan nfoPlan,
        ImageSavePlan imagePlan,
        IEnumerable<ConcertSaveItemKey> items,
        IEnumerable<ConcertSaveProblem> problems)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException(
                "A concert save plan requires an identity.",
                nameof(planId));
        }

        ArgumentNullException.ThrowIfNull(nfoPlan);
        ArgumentNullException.ThrowIfNull(imagePlan);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(problems);

        ConcertSaveItemKey[] itemSnapshot = items.ToArray();
        if (itemSnapshot.Distinct().Count() != itemSnapshot.Length)
        {
            throw new ArgumentException(
                "A concert save plan cannot contain duplicate item keys.",
                nameof(items));
        }

        PlanId = planId;
        NfoPlan = nfoPlan;
        ImagePlan = imagePlan;
        Items = Array.AsReadOnly(itemSnapshot);
        Problems = Array.AsReadOnly(problems.ToArray());
        AttemptState = new ConcertSaveAttemptState();
    }

    public Guid PlanId { get; }

    public IReadOnlyList<ConcertSaveItemKey> Items { get; }

    public IReadOnlyList<ConcertSaveProblem> Problems { get; }

    public bool CanExecute => Problems.Count == 0;

    internal NfoSavePlan NfoPlan { get; }

    internal ImageSavePlan ImagePlan { get; }

    internal ConcertSaveAttemptState AttemptState { get; }
}
