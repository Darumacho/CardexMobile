using CardexMobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CardexMobile.ViewModels;

// Une vignette de la grille du Pokédex (voir PokedexPage.xaml) — équivalent mobile de
// PokedexEntryViewModel côté desktop, réduit à ce qu'affiche la grille (le détail complet est
// recalculé séparément par PokedexDetailPageViewModel quand on tape dessus, pas gardé en mémoire ici).
public partial class PokedexGridItem : ObservableObject
{
    public int Number { get; }
    public string DisplayNumber => $"#{Number:000}";
    public int OwnedCount { get; }
    public bool IsOwned => OwnedCount > 0;
    public bool IsUnowned => !IsOwned;
    public string Name { get; }
    public IReadOnlyList<string> Types { get; }

    // Nom réel, utilisé uniquement pour le filtrage de recherche (pas affiché si non possédé) — même
    // choix que FilteredEntries côté desktop : on matche sur le vrai nom même masqué à l'écran, pour
    // pouvoir retrouver/cliquer une espèce non encore possédée.
    private readonly string _realName;

    // Chargé en asynchrone après construction (voir LocalPokemonSpriteCache, même convention) pour
    // ne pas bloquer l'affichage initial de la grille de 1025 vignettes.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSprite))]
    private ImageSource? _sprite;

    public bool HasSprite => Sprite is not null;

    public PokedexGridItem(int number, string name, int ownedCount, IReadOnlyList<string> types)
    {
        Number = number;
        OwnedCount = ownedCount;
        Types = types;
        _realName = name;
        Name = ownedCount > 0 ? name : "???";
    }

    public bool Matches(string query) =>
        _realName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        Number.ToString().Contains(query.TrimStart('#'));

    public async Task LoadSpriteAsync()
    {
        if (!IsOwned) return;
        Sprite = await PokedexSpriteCache.GetSpriteAsync(Number);
    }
}
