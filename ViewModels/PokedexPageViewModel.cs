using CardexMobile.Data;
using CardexMobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace CardexMobile.ViewModels;

// Grille du Pokédex (voir PokedexPage.xaml) — portage mobile de PokedexViewModel côté desktop,
// réduit à la grille : le détail s'ouvre en poussant PokedexDetailPage (navigation Shell) plutôt
// qu'un volet partagé comme sur desktop (écran trop étroit sur mobile pour une disposition maître/
// détail). IsOwned recalculé à chaque ouverture de la page (voir OnAppearing dans le code-behind),
// pas abonné aux changements de collection pendant que la page est affichée.
public partial class PokedexPageViewModel : ObservableObject
{
    private readonly MobileAppDbContext _db;

    // Ordre classique des 18 types (voir Assets/Images/type_*.png).
    private static readonly string[] TypeNames =
    [
        "Normal", "Fire", "Water", "Electric", "Grass", "Ice", "Fighting", "Poison",
        "Ground", "Flying", "Psychic", "Bug", "Rock", "Ghost", "Dragon", "Dark", "Steel", "Fairy",
    ];

    // Bornes de numéro national par génération (constantes du jeu, mêmes valeurs que desktop).
    private static readonly Dictionary<string, (int Min, int Max)> GenerationRanges = new()
    {
        ["I"] = (1, 151), ["II"] = (152, 251), ["III"] = (252, 386), ["IV"] = (387, 493),
        ["V"] = (494, 649), ["VI"] = (650, 721), ["VII"] = (722, 809), ["VIII"] = (810, 905),
        ["IX"] = (906, 1025),
    };

    public ObservableCollection<PokedexGridItem> Entries { get; } = [];
    public ObservableCollection<PokedexFilterOption> TypeOptions { get; } = new(TypeNames.Select(t => new PokedexFilterOption(t)));
    public ObservableCollection<PokedexFilterOption> GenerationOptions { get; } = new(GenerationRanges.Keys.Select(g => new PokedexFilterOption(g)));

    [ObservableProperty] private int _ownedCount;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isFilterPanelVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredEntries))]
    private string _searchText = "";

    public PokedexPageViewModel(MobileAppDbContext db)
    {
        _db = db;
        foreach (var option in TypeOptions) option.PropertyChanged += OnFilterOptionChanged;
        foreach (var option in GenerationOptions) option.PropertyChanged += OnFilterOptionChanged;
    }

    private void OnFilterOptionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) =>
        OnPropertyChanged(nameof(FilteredEntries));

    public IEnumerable<PokedexGridItem> FilteredEntries
    {
        get
        {
            IEnumerable<PokedexGridItem> result = Entries;

            var query = SearchText.Trim();
            if (query.Length > 0)
                result = result.Where(e => e.Matches(query));

            var selectedTypes = TypeOptions.Where(o => o.IsSelected).Select(o => o.Name.ToLowerInvariant()).ToHashSet();
            if (selectedTypes.Count > 0)
                result = result.Where(e => e.Types.Any(selectedTypes.Contains));

            var selectedGens = GenerationOptions.Where(o => o.IsSelected).Select(o => GenerationRanges[o.Name]).ToList();
            if (selectedGens.Count > 0)
                result = result.Where(e => selectedGens.Any(r => e.Number >= r.Min && e.Number <= r.Max));

            return result;
        }
    }

    [RelayCommand]
    private void ToggleFilterPanel() => IsFilterPanelVisible = !IsFilterPanelVisible;

    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var all = await PokedexDataService.LoadAllAsync();
            var counts = await PokedexDataService.GetOwnedCountsAsync(_db);
            TotalCount = all.Count;
            OwnedCount = counts.Count;

            Entries.Clear();
            foreach (var entry in all)
                Entries.Add(new PokedexGridItem(entry.Number, entry.Name, counts.GetValueOrDefault(entry.Number), entry.Types));

            // Chargement des sprites en parallèle, sans bloquer l'affichage de la grille (voir
            // PokedexGridItem.LoadSpriteAsync) — seules les espèces possédées en ont besoin.
            foreach (var item in Entries)
                _ = item.LoadSpriteAsync();

            // FilteredEntries est dérivée d'Entries (ObservableCollection) mais ne s'y abonne pas
            // elle-même : sans ce signal manuel, le CollectionView lié à FilteredEntries resterait
            // vide après ce premier chargement.
            OnPropertyChanged(nameof(FilteredEntries));
        }
        finally
        {
            IsBusy = false;
        }
    }
}
