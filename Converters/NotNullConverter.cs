using System.Globalization;

namespace CardexMobile.Converters;

// Pokédex (PokedexDetailPage) : bascule l'IsVisible d'un élément selon qu'une valeur liée
// (ImageSource, string condition...) est présente ou non.
public class NotNullConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && (value is not string s || !string.IsNullOrEmpty(s));

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
