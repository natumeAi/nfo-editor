namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoFieldEdit<T>
{
    private readonly T? value;

    internal NfoFieldEdit(NfoFieldEditKind kind, T? value)
    {
        Kind = kind;
        this.value = value;
    }

    public NfoFieldEditKind Kind { get; }

    public T Value => Kind == NfoFieldEditKind.Set
        ? value!
        : throw new InvalidOperationException("Only a set field edit has a value.");
}

public static class NfoFieldEdit
{
    public static NfoFieldEdit<T> Unchanged<T>()
    {
        return new NfoFieldEdit<T>(NfoFieldEditKind.Unchanged, default);
    }

    public static NfoFieldEdit<T> Clear<T>()
    {
        return new NfoFieldEdit<T>(NfoFieldEditKind.Clear, default);
    }

    public static NfoFieldEdit<T> Set<T>(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new NfoFieldEdit<T>(NfoFieldEditKind.Set, value);
    }
}
