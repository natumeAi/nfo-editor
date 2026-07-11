namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSavePlan
{
    internal NfoSavePlan(
        Guid planId,
        IEnumerable<NfoSavePlanItem> items,
        IEnumerable<NfoSavePlanExclusion> exclusions,
        IEnumerable<NfoSaveProblem> problems)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException("A save plan requires an identity.", nameof(planId));
        }

        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(exclusions);
        ArgumentNullException.ThrowIfNull(problems);

        PlanId = planId;
        Items = Array.AsReadOnly(items.ToArray());
        Exclusions = Array.AsReadOnly(exclusions.ToArray());
        Problems = Array.AsReadOnly(problems.ToArray());
    }

    public Guid PlanId { get; }

    public IReadOnlyList<NfoSavePlanItem> Items { get; }

    public IReadOnlyList<NfoSavePlanExclusion> Exclusions { get; }

    public IReadOnlyList<NfoSaveProblem> Problems { get; }

    public bool CanExecute => Problems.Count == 0;
}
