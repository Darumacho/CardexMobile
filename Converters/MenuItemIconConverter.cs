using System.Globalization;

namespace CardexMobile.Converters;

// Shell.MenuItemTemplate (voir AppShell.xaml) ne reçoit, comme BindingContext, qu'un objet proxy
// qui ne transmet pas MenuItem.IconImageSource (confirmé par uiautomator dump le 2026-12-18 :
// {Binding IconImageSource} évalue toujours null, même quand la propriété est bien posée en XAML —
// seul {Binding Text} est fiable). On route donc l'icône via le Text déjà affiché plutôt que via
// IconImageSource ; les autres MenuItem (ex. "Sync collection") retombent sur null, laissant le
// Label emoji 🔄 (sous l'Image, vide donc transparent) visible à sa place.
public class MenuItemIconConverter : IValueConverter
{
    private static bool HasIcon(object? value) =>
        value is string s && (s == "Switch to Japanese sets" || s == "Switch to English sets");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        HasIcon(value) ? "language_icon.svg" : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}

// Masque le Label emoji 🔄 quand MenuItemIconConverter affiche une vraie Image à la place (sinon
// les deux se superposent — le fond arrondi coloré de l'emoji dépasse derrière l'icône, confirmé
// par l'utilisateur le 2026-12-18).
public class MenuItemHasNoIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        !(value is string s && (s == "Switch to Japanese sets" || s == "Switch to English sets"));

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}
