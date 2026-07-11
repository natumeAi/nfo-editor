namespace LiveNfoEditor.Core.Portability;

public sealed class AppLogField
{
    public AppLogField(AppLogFieldName name, AppLogFieldValue value)
    {
        if (!Enum.IsDefined(name) || name == AppLogFieldName.None)
        {
            throw new ArgumentOutOfRangeException(nameof(name));
        }

        ArgumentNullException.ThrowIfNull(value);
        Name = name;
        Value = value;
    }

    public AppLogFieldName Name { get; }

    public AppLogFieldValue Value { get; }
}
