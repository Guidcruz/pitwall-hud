using System.Globalization;
using System.Windows.Data;

namespace PitWall.UI.Converters;

/// <summary>
/// Liga um grupo de RadioButtons (pílulas) a uma propriedade enum ou numérica:
/// <c>IsChecked="{Binding Theme, Converter={StaticResource EnumEquals}, ConverterParameter=Dark}"</c>.
/// </summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is string name
        && string.Equals(System.Convert.ToString(value, CultureInfo.InvariantCulture), name, StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is not string name)
            return Binding.DoNothing;
        return targetType.IsEnum
            ? Enum.Parse(targetType, name)
            : System.Convert.ChangeType(name, targetType, CultureInfo.InvariantCulture);
    }
}

/// <summary>Mostra um elemento só quando o valor é o do parâmetro (abas: <c>ConverterParameter=2</c>).</summary>
public sealed class EqualsVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is string name
        && string.Equals(System.Convert.ToString(value, CultureInfo.InvariantCulture), name, StringComparison.Ordinal)
            ? System.Windows.Visibility.Visible
            : System.Windows.Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
