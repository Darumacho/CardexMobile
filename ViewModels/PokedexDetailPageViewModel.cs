using CardexMobile.Data;
using CardexMobile.Models;
using CardexMobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CardexMobile.ViewModels;

// Nœud de la chaîne d'évolution aplati pour un affichage mobile en liste indentée façon arbre (une
// flèche + condition par maillon, indentation par profondeur pour montrer les ramifications comme
// Évoli) — plus robuste qu'un DataTemplate auto-référencé et plus adapté à un écran étroit que la
// disposition côte-à-côte du desktop.
public partial class PokedexEvolutionRow : ObservableObject
{
    public int Number { get; }
    public string Name { get; }
    public string? Condition { get; }
    public int Depth { get; }
    public bool IsCurrent { get; }
    public bool HasCondition => !string.IsNullOrEmpty(Condition);
    public double IndentWidth => Depth * 28;

    [ObservableProperty] private ImageSource? _sprite;

    public PokedexEvolutionRow(int number, string name, string? condition, int depth, bool isCurrent)
    {
        Number = number;
        Name = name;
        Condition = condition;
        Depth = depth;
        IsCurrent = isCurrent;
    }

    public async Task LoadSpriteAsync() => Sprite = await PokedexSpriteCache.GetSpriteAsync(Number);
}

public partial class PokedexDetailPageViewModel : ObservableObject, IQueryAttributable
{
    private readonly MobileAppDbContext _db;

    public PokedexDetailPageViewModel(MobileAppDbContext db)
    {
        _db = db;
    }

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private int _number;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _displayNumber = "";
    [ObservableProperty] private string _genus = "";
    [ObservableProperty] private bool _isOwned;
    [ObservableProperty] private int _ownedCount;
    [ObservableProperty] private string _ownedCountText = "";
    [ObservableProperty] private ImageSource? _artwork;
    [ObservableProperty] private bool _isLoadingArtwork;
    [ObservableProperty] private string _heightText = "";
    [ObservableProperty] private string _weightText = "";
    [ObservableProperty] private IReadOnlyList<string> _typeIconFiles = [];
    [ObservableProperty] private IReadOnlyList<PokedexAbility> _abilities = [];
    [ObservableProperty] private IReadOnlyList<PokedexStatRow> _statRows = [];
    [ObservableProperty] private IReadOnlyList<PokedexForm> _forms = [];
    [ObservableProperty] private bool _hasForms;
    [ObservableProperty] private IReadOnlyList<PokedexEvolutionRow> _evolutionRows = [];
    [ObservableProperty] private bool _hasEvolution;

    [ObservableProperty] private IReadOnlyList<PokedexFlavorText> _descriptions = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDescriptionText))]
    private PokedexFlavorText? _selectedDescription;

    public string SelectedDescriptionText => SelectedDescription?.Text ?? "";

    [RelayCommand]
    private void SelectDescription(PokedexFlavorText description) => SelectedDescription = description;

    [ObservableProperty] private IReadOnlyList<PokedexGenSpriteTab> _generationSprites = [];
    [ObservableProperty] private bool _hasGenerationSprites;

    [ObservableProperty] private PokedexGenSpriteTab? _selectedGenSprites;

    [RelayCommand]
    private async Task SelectGenSpritesAsync(PokedexGenSpriteTab tab)
    {
        SelectedGenSprites = tab;
        await tab.EnsureLoadedAsync();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("number", out var raw) && int.TryParse(raw?.ToString(), out var number))
            Number = number;
    }

    public async Task LoadAsync()
    {
        if (Number <= 0 || IsBusy) return;
        IsBusy = true;
        Artwork = null;
        try
        {
            var all = await PokedexDataService.LoadAllAsync();
            var entry = all.FirstOrDefault(e => e.Number == Number);
            if (entry is null) return;

            var counts = await PokedexDataService.GetOwnedCountsAsync(_db);
            OwnedCount = counts.GetValueOrDefault(Number);
            IsOwned = OwnedCount > 0;
            OwnedCountText = OwnedCount == 1 ? "You own 1 card of this Pokémon" : $"You own {OwnedCount} cards of this Pokémon";

            DisplayNumber = $"#{entry.Number:000}";
            Name = IsOwned ? entry.Name : "???";
            Genus = entry.Genus;
            HeightText = $"{entry.HeightDm / 10.0:0.0} m";
            WeightText = $"{entry.WeightHg / 10.0:0.0} kg";
            TypeIconFiles = PokedexStatsHelper.BuildTypeIconFiles(entry.Types);
            Abilities = entry.Abilities;
            StatRows = PokedexStatsHelper.BuildStatRows(entry.Hp, entry.Attack, entry.Defense, entry.SpAttack, entry.SpDefense, entry.Speed);
            Forms = entry.Forms;
            HasForms = IsOwned && entry.Forms.Count > 0;

            Descriptions = entry.Descriptions;
            SelectedDescription = entry.Descriptions.Count > 0 ? entry.Descriptions[0] : null;

            var genTabs = entry.GenerationSprites.Select(g => new PokedexGenSpriteTab(g)).ToList();
            GenerationSprites = genTabs;
            HasGenerationSprites = IsOwned && genTabs.Count > 0;
            SelectedGenSprites = genTabs.Count > 0 ? genTabs[0] : null;
            if (SelectedGenSprites is not null)
                _ = SelectedGenSprites.EnsureLoadedAsync();

            var rows = new List<PokedexEvolutionRow>();
            if (entry.EvolutionChain is not null) Flatten(entry.EvolutionChain, 0, Number, rows);
            EvolutionRows = rows;
            HasEvolution = IsOwned && rows.Count > 1;
            foreach (var row in rows)
                _ = row.LoadSpriteAsync();

            if (IsOwned && !string.IsNullOrEmpty(entry.ArtworkUrl))
            {
                IsLoadingArtwork = true;
                try { Artwork = ImageSource.FromUri(new Uri(entry.ArtworkUrl)); }
                finally { IsLoadingArtwork = false; }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static void Flatten(PokedexEvolutionNode node, int depth, int currentNumber, List<PokedexEvolutionRow> output)
    {
        output.Add(new PokedexEvolutionRow(node.Number, node.Name, node.Condition, depth, node.Number == currentNumber));
        foreach (var child in node.Children)
            Flatten(child, depth + 1, currentNumber, output);
    }
}
