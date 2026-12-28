using CommunityToolkit.Mvvm.ComponentModel;

namespace CardexMobile.ViewModels;

// Une puce de filtre (Type ou Génération) sur PokedexPage — choix multiples : chaque option est une
// case indépendante qu'on tape pour (dés)activer, pas de popup dédiée (plus simple sur petit écran
// que l'équivalent desktop à cases à cocher dans un menu déroulant).
public partial class PokedexFilterOption(string name) : ObservableObject
{
    public string Name { get; } = name;
    [ObservableProperty] private bool _isSelected;

    // Uniquement utilisé par la puce Type (voir PokedexPage.xaml) — même convention de nom de
    // fichier que PokedexStatsHelper.BuildTypeIconFiles (Resources/Images/type_{nom}.png). Sans
    // objet pour une puce Génération, mais inoffensif puisque son DataTemplate ne le référence pas.
    public string IconFile => $"type_{Name.ToLowerInvariant()}.png";
}
