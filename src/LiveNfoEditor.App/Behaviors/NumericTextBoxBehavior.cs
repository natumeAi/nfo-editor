using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LiveNfoEditor.App.Behaviors;

public static class NumericTextBoxBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(NumericTextBoxBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsEnabledProperty);
    }

    public static void SetIsEnabled(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsEnabledProperty, value);
    }

    private static void OnIsEnabledChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs eventArgs)
    {
        if (dependencyObject is not TextBox textBox)
        {
            throw new ArgumentException(
                "The numeric input behavior can only be attached to a TextBox.",
                nameof(dependencyObject));
        }

        if ((bool)eventArgs.NewValue)
        {
            textBox.PreviewTextInput += OnPreviewTextInput;
            DataObject.AddPastingHandler(textBox, OnPasting);
        }
        else
        {
            textBox.PreviewTextInput -= OnPreviewTextInput;
            DataObject.RemovePastingHandler(textBox, OnPasting);
        }
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !ContainsOnlyAsciiDigits(e.Text);
    }

    private static void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true)
            || e.SourceDataObject.GetData(DataFormats.UnicodeText, true)
                is not string text
            || !ContainsOnlyAsciiDigits(text))
        {
            e.CancelCommand();
        }
    }

    private static bool ContainsOnlyAsciiDigits(string value)
    {
        return value.All(static character => character is >= '0' and <= '9');
    }
}
