using System.Globalization;

namespace CardexMobile.Converters;

// Pokédex (PokedexDetailPage, onglets Description) : compare deux valeurs liées (ex. la génération
// de cet onglet vs celle actuellement sélectionnée) et retourne une couleur de fond selon l'égalité —
// MAUI n'a pas d'équivalent direct du DataTrigger WPF comparant deux bindings entre eux.
public class EqualsToColorConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length != 3) return Colors.Transparent;
        var equal = Equals(values[0], values[1]);
        return equal ? (values[2] as Color ?? Colors.Transparent) : Colors.Transparent;
    }

    public object?[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
