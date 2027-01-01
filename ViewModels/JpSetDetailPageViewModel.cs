using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cardex.Models;
using Cardex.Services;
using CardexMobile.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;

namespace CardexMobile.ViewModels;

// Carte du catalogue japonais, étape 2 (suivi de possession — voir project_japanese_sets côté
// desktop). Même forme que CardItem (EN), mais sans CM/TCG (pas de marché pour le JP) ni détail par
// langue (une carte JP est déjà une impression japonaise, pas une "variante langue" d'elle-même).
public partial class JpCardItem : ObservableObject
{
    public string  CardId   { get; init; } = "";
    public string  Name     { get; init; } = "";
    public string  Number   { get; init; } = "";
    public string  SetId    { get; init; } = "";
    public string  ImageUrl { get; init; } = "";
    public string? Rarity   { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOwned))]
    [NotifyPropertyChangedFor(nameof(BorderState))]
    private int _quantity;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FavoriteIcon))]
    [NotifyPropertyChangedFor(nameof(BorderState))]
    private bool _isWanted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExcludedOpacity))]
    private bool _isExcluded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HoloOpacity))]
    private bool _isHolo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FirstEditionOpacity))]
    private bool _is1stEdition;

    // Le tampon "1st Edition" côté japonais a existé de l'Expansion Pack original jusqu'à "Darkness,
    // and to Light" inclus (voir JpSetDetailPageViewModel.LoadAsync) — même principe que
    // CardItem.SupportsFirstEdition côté EN.
    public bool SupportsFirstEdition { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TagLabel))]
    [NotifyPropertyChangedFor(nameof(TagDotColor))]
    private TagItem? _selectedTag;

    public bool   IsOwned         => Quantity > 0;
    public bool   HasRarity       => Rarity is not null;
    public string FavoriteIcon    => IsWanted ? "★" : "☆";
    public double ExcludedOpacity => IsExcluded ? 0.45 : 1.0;
    public double HoloOpacity     => IsHolo ? 1.0 : 0.4;
    public double FirstEditionOpacity => Is1stEdition ? 1.0 : 0.4;
    public string TagLabel        => SelectedTag?.Name ?? "+ Tag";
    public Microsoft.Maui.Graphics.Color TagDotColor => SelectedTag?.SwatchColor ?? Microsoft.Maui.Graphics.Colors.Transparent;

    // Même motif que CardItem.BorderState (EN) : état exclusif plutôt que plusieurs DataTrigger
    // indépendants sur Stroke, dont la résolution n'est pas fiable en MAUI quand plusieurs sont
    // vrais à la fois.
    public string BorderState => IsOwned ? "Owned" : IsWanted ? "Wanted" : "None";

    public Func<JpCardItem, Task>? OnToggleFavorite { get; set; }
    public Func<JpCardItem, Task>? OnToggleExcluded { get; set; }
    public Func<JpCardItem, Task>? OnIncrement      { get; set; }
    public Func<JpCardItem, Task>? OnDecrement      { get; set; }
    public Func<JpCardItem, Task>? OnToggleOwned    { get; set; }
    public Func<JpCardItem, Task>? OnToggleHolo     { get; set; }
    public Func<JpCardItem, Task>? OnToggleFirstEdition { get; set; }
    public Func<JpCardItem, Task>? OnOpenHd         { get; set; }
    public Func<JpCardItem, TagItem?, Task>? OnTagChanged { get; set; }

    partial void OnSelectedTagChanged(TagItem? value)
    {
        if (OnTagChanged is not null) _ = OnTagChanged(this, value);
    }

    [RelayCommand] private Task ToggleFavorite() => OnToggleFavorite?.Invoke(this) ?? Task.CompletedTask;
    [RelayCommand] private Task ToggleExcluded() => OnToggleExcluded?.Invoke(this) ?? Task.CompletedTask;
    [RelayCommand] private Task Increment()      => OnIncrement?.Invoke(this)      ?? Task.CompletedTask;
    [RelayCommand] private Task Decrement()      => OnDecrement?.Invoke(this)      ?? Task.CompletedTask;
    [RelayCommand] private Task ToggleOwned()    => OnToggleOwned?.Invoke(this)    ?? Task.CompletedTask;
    [RelayCommand] private Task ToggleHolo()     => OnToggleHolo?.Invoke(this)     ?? Task.CompletedTask;
    [RelayCommand] private Task ToggleFirstEdition() => OnToggleFirstEdition?.Invoke(this) ?? Task.CompletedTask;
    [RelayCommand] private Task OpenHd()         => OnOpenHd?.Invoke(this)         ?? Task.CompletedTask;
}

public partial class JpSetDetailPageViewModel : ObservableObject, IQueryAttributable
{
    private readonly MobileAppDbContext _db;
    private readonly AppSettings _settings;

    public ObservableCollection<JpCardItem> Cards { get; } = [];
    public ObservableCollection<TagItem> Tags { get; } = [];
    public bool HasTags => Tags.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredCards))]
    [NotifyPropertyChangedFor(nameof(HasNoCards))]
    private string _searchText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredCards))]
    [NotifyPropertyChangedFor(nameof(HasNoCards))]
    [NotifyPropertyChangedFor(nameof(HideOwnedLabel))]
    private bool _hideOwned;

    public string HideOwnedLabel => HideOwned ? "Unhide owned" : "Hide owned";

    [RelayCommand]
    private void ToggleHideOwned() => HideOwned = !HideOwned;

    [ObservableProperty] private string _setId = "";
    [ObservableProperty] private string _setName = "";
    [ObservableProperty] private string _logoUrl = "";
    [ObservableProperty] private bool   _isBusy;
    [ObservableProperty] private string _loadingText = "Loading…";
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private int    _ownedCount;
    [ObservableProperty] private int    _total;
    [ObservableProperty] private bool   _isSetFavorite;

    public string CompletionText  => $"{OwnedCount} / {Total}";
    public double CompletionRatio => Total > 0 ? (double)OwnedCount / Total : 0;
    public string SetFavoriteIcon => IsSetFavorite ? "★" : "☆";
    public bool   AllOwned        => Cards.Count > 0 && Cards.All(c => c.IsOwned);
    public string ToggleAllLabel  => AllOwned ? "Uncheck all" : "Check all";
    public bool   HasLogo         => !string.IsNullOrEmpty(LogoUrl);
    public bool   HasNoCards      => !IsBusy && FilteredCards.Count == 0;
    public string EmptyStateText  => ErrorMessage ?? "No cards found";

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(HasNoCards));
    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(EmptyStateText));
    partial void OnLogoUrlChanged(string value) => OnPropertyChanged(nameof(HasLogo));
    partial void OnIsSetFavoriteChanged(bool value) => OnPropertyChanged(nameof(SetFavoriteIcon));

    public IReadOnlyList<JpCardItem> FilteredCards
    {
        get
        {
            IEnumerable<JpCardItem> cards = Cards;
            if (HideOwned) cards = cards.Where(c => !c.IsOwned);

            if (string.IsNullOrWhiteSpace(SearchText)) return cards as IReadOnlyList<JpCardItem> ?? cards.ToList();
            var q = SearchText.Trim();
            return cards.Where(c =>
                c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Number.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
    }

    public JpSetDetailPageViewModel(MobileAppDbContext db, AppSettings settings)
    {
        _db = db;
        _settings = settings;
    }

    // Port du réglage desktop ShowJapaneseNativeNames (voir project_japanese_sets).
    private string ResolveJpName(string nativeName, string? nameEn) =>
        _settings.ShowJapaneseNativeNames || string.IsNullOrEmpty(nameEn) ? nativeName : nameEn;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("setId", out var sid)) SetId = sid?.ToString() ?? "";
        if (query.TryGetValue("setName", out var sname)) SetName = Uri.UnescapeDataString(sname?.ToString() ?? "");
        Cards.Clear();
        SearchText = "";
        HideOwned = false;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (string.IsNullOrEmpty(SetId) || IsBusy) return;
        IsBusy = true;
        LoadingText = "Loading…";
        ErrorMessage = null;
        try
        {
            IsSetFavorite = await _db.FavoriteSets.AnyAsync(f => f.SetId == SetId);
            var setMeta = await _db.CachedJpSets.Where(s => s.SetId == SetId).FirstOrDefaultAsync();
            LogoUrl = setMeta?.LogoUrl ?? "";

            Tags.Clear();
            foreach (var t in await _db.Tags.OrderBy(t => t.Id).ToListAsync())
                Tags.Add(new TagItem { Id = t.Id, Name = t.Name, Color = t.Color });
            OnPropertyChanged(nameof(HasTags));

            var cached = await _db.CachedJpCards.Where(c => c.SetId == SetId)
                .OrderBy(c => c.SortOrder).ToListAsync();

            // Même piège que côté desktop (voir project_japanese_sets) : un set visité avant que
            // l'API ne lui fournisse des images restait bloqué pour toujours avec un cache "sans
            // image" une fois mis en cache — on retente un fetch frais dans ce cas.
            var isStale = cached.Count > 0 && cached.All(c => string.IsNullOrEmpty(c.ImageSmall));

            if (cached.Count == 0 || isStale)
            {
                var apiCards = await FetchFromApiAsync();
                if (apiCards.Count == 0)
                {
                    if (cached.Count == 0)
                    {
                        ErrorMessage = "Could not load cards (API unavailable or rate-limited — try again in a moment).";
                        return;
                    }
                    // Refetch indisponible mais un cache (même sans image) existe déjà : on l'affiche.
                }
                else
                {
                    if (isStale)
                    {
                        _db.CachedJpCards.RemoveRange(cached);
                        await _db.SaveChangesAsync();
                    }
                    _db.CachedJpCards.AddRange(apiCards);
                    await _db.SaveChangesAsync();
                    cached = await _db.CachedJpCards.Where(c => c.SetId == SetId)
                        .OrderBy(c => c.SortOrder).ToListAsync();
                }
            }

            var cardIds = cached.Select(c => c.CardId).ToList();
            var ownedRows = await _db.OwnedJpCards.Where(o => cardIds.Contains(o.CardId)).ToListAsync();
            var owned    = ownedRows.ToDictionary(o => o.CardId, o => o.Quantity);
            var holoIds  = ownedRows.Where(o => o.IsHolo).Select(o => o.CardId).ToHashSet();
            var firstEditionIds = ownedRows.Where(o => o.Is1stEdition).Select(o => o.CardId).ToHashSet();
            // Jusqu'à "Darkness, and to Light" (neo4) inclus — séries ポケットモンスターカードゲーム
            // (Expansion Pack à Leader's Stadium/Challenge from the Darkness) et ポケモンカード★neo
            // (neo1-4), confirmé par releaseDate dans CachedJpSets (le set suivant, P
            // Promotional/e-Series, n'a plus ce tampon).
            var supportsFirstEdition = setMeta?.Series is "ポケットモンスターカードゲーム" or "ポケモンカード★neo";
            var wanted   = (await _db.WantedJpCards.Where(w => cardIds.Contains(w.CardId)).Select(w => w.CardId).ToListAsync()).ToHashSet();
            var excluded = (await _db.ExcludedJpCards.Where(e => cardIds.Contains(e.CardId)).Select(e => e.CardId).ToListAsync()).ToHashSet();
            var cardTags = await _db.CardJpTags.Where(ct => cardIds.Contains(ct.CardId)).ToDictionaryAsync(ct => ct.CardId, ct => ct.TagId);

            Cards.Clear();
            foreach (var c in cached)
            {
                var item = new JpCardItem
                {
                    CardId = c.CardId,
                    Name = ResolveJpName(c.Name, c.NameEn),
                    Number = c.Number, SetId = c.SetId, ImageUrl = c.ImageSmall ?? "", Rarity = c.Rarity,
                    Quantity   = owned.GetValueOrDefault(c.CardId),
                    IsWanted   = wanted.Contains(c.CardId),
                    IsExcluded = excluded.Contains(c.CardId),
                    IsHolo     = holoIds.Contains(c.CardId),
                    Is1stEdition = firstEditionIds.Contains(c.CardId),
                    SupportsFirstEdition = supportsFirstEdition,
                    SelectedTag = cardTags.TryGetValue(c.CardId, out var tagId)
                        ? Tags.FirstOrDefault(t => t.Id == tagId)
                        : null
                };
                item.OnToggleFavorite = ToggleFavoriteAsync;
                item.OnToggleExcluded = ToggleExcludedAsync;
                item.OnIncrement      = IncrementAsync;
                item.OnDecrement      = DecrementAsync;
                item.OnToggleOwned    = ToggleOwnedAsync;
                item.OnToggleHolo     = ToggleHoloAsync;
                item.OnToggleFirstEdition = ToggleFirstEditionAsync;
                item.OnOpenHd         = NavigateToZoomAsync;
                item.OnTagChanged     = OnCardTagChangedAsync;
                Cards.Add(item);
            }

            RefreshCompletion();
            OnPropertyChanged(nameof(FilteredCards));
            OnPropertyChanged(nameof(HasNoCards));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Toujours le même fetch que LoadAsync (pas de pokemontcg.io de secours — un seul catalogue
    // source pour le JP), réutilisé aussi par le bouton "⟳ Refresh".
    private async Task<List<CachedJpCard>> FetchFromApiAsync()
    {
        var apiKey = await LoadCardexApiKeyAsync();
        var cardexApi = new CardexApiService(apiKey);
        var apiCards = await cardexApi.GetJpSetCardsAsync(SetId);
        var order = 0;
        return apiCards.Select(c => new CachedJpCard
        {
            CardId = c.Id, SetId = c.SetId, Name = c.Name, NameEn = c.NameEn ?? "", Number = c.Number,
            ImageSmall = c.ImageSmall, ImageLarge = c.ImageLarge, Rarity = c.Rarity,
            Supertype = c.Supertype,
            Types = c.Types is { Count: > 0 } ? string.Join(", ", c.Types) : null,
            SortOrder = order++
        }).ToList();
    }

    [RelayCommand]
    private async Task RefreshSetAsync()
    {
        if (string.IsNullOrEmpty(SetId) || IsBusy) return;
        Cards.Clear();
        IsBusy = true;
        LoadingText = "Refreshing…";
        try
        {
            var apiCards = await FetchFromApiAsync();
            if (apiCards.Count > 0)
            {
                await _db.CachedJpCards.Where(c => c.SetId == SetId).ExecuteDeleteAsync();
                _db.CachedJpCards.AddRange(apiCards);
                await _db.SaveChangesAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
        await LoadAsync();
    }

    private static async Task<string> LoadCardexApiKeyAsync()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("cardex-api-key.txt");
            using var reader = new StreamReader(stream);
            return (await reader.ReadToEndAsync()).Trim();
        }
        catch { return ""; }
    }

    [RelayCommand]
    private async Task ToggleSetFavoriteAsync()
    {
        IsSetFavorite = !IsSetFavorite;
        var entry = await _db.FavoriteSets.FindAsync(SetId);
        if (IsSetFavorite) { if (entry is null) _db.FavoriteSets.Add(new FavoriteSet { SetId = SetId }); }
        else if (entry is not null) _db.FavoriteSets.Remove(entry);
        await _db.SaveChangesAsync();
    }

    private async Task ToggleFavoriteAsync(JpCardItem card)
    {
        card.IsWanted = !card.IsWanted;
        var entry = await _db.WantedJpCards.FindAsync(card.CardId);
        if (card.IsWanted) { if (entry is null) _db.WantedJpCards.Add(new WantedJpCard { CardId = card.CardId, SetId = card.SetId }); }
        else if (entry is not null) _db.WantedJpCards.Remove(entry);
        await _db.SaveChangesAsync();
    }

    private async Task ToggleExcludedAsync(JpCardItem card)
    {
        card.IsExcluded = !card.IsExcluded;
        var entry = await _db.ExcludedJpCards.FindAsync(card.CardId);
        if (card.IsExcluded) { if (entry is null) _db.ExcludedJpCards.Add(new ExcludedJpCard { CardId = card.CardId, SetId = card.SetId }); }
        else if (entry is not null) _db.ExcludedJpCards.Remove(entry);
        await _db.SaveChangesAsync();
        RefreshCompletion();
    }

    private async Task IncrementAsync(JpCardItem card)
    {
        card.Quantity++;
        await SaveOwnedAsync(card);
        RefreshCompletion();
    }

    private async Task DecrementAsync(JpCardItem card)
    {
        if (card.Quantity <= 0) return;
        card.Quantity--;
        await SaveOwnedAsync(card);
        RefreshCompletion();
    }

    private async Task ToggleOwnedAsync(JpCardItem card)
    {
        card.Quantity = card.Quantity > 0 ? 0 : 1;
        await SaveOwnedAsync(card);
        RefreshCompletion();
    }

    // Pas de sens de marquer "holo" une carte non possédée — le toggle est masqué dans la vue tant
    // que !card.IsOwned (voir JpSetDetailPage.xaml), donc l'entrée OwnedJpCards existe toujours ici
    // en pratique ; no-op défensif sinon plutôt que de créer une possession.
    private async Task ToggleHoloAsync(JpCardItem card)
    {
        var entry = await _db.OwnedJpCards.FindAsync(card.CardId);
        if (entry is null) return;
        card.IsHolo = !card.IsHolo;
        entry.IsHolo = card.IsHolo;
        await _db.SaveChangesAsync();
    }

    // Même garde que ToggleHoloAsync ci-dessus — masqué dans la vue tant que !card.IsOwned ou
    // !card.SupportsFirstEdition (voir JpSetDetailPage.xaml).
    private async Task ToggleFirstEditionAsync(JpCardItem card)
    {
        var entry = await _db.OwnedJpCards.FindAsync(card.CardId);
        if (entry is null) return;
        card.Is1stEdition = !card.Is1stEdition;
        entry.Is1stEdition = card.Is1stEdition;
        await _db.SaveChangesAsync();
    }

    private async Task SaveOwnedAsync(JpCardItem card)
    {
        var entry = await _db.OwnedJpCards.FindAsync(card.CardId);
        if (card.Quantity > 0)
        {
            if (entry is null) _db.OwnedJpCards.Add(new OwnedJpCard { CardId = card.CardId, SetId = card.SetId, Quantity = card.Quantity });
            else entry.Quantity = card.Quantity;
        }
        else if (entry is not null) _db.OwnedJpCards.Remove(entry);
        await _db.SaveChangesAsync();
        // Pas d'AchievementChecks : ne portent que sur la collection EN (voir project_japanese_sets).
    }

    private async Task OnCardTagChangedAsync(JpCardItem card, TagItem? tag)
    {
        var entry = await _db.CardJpTags.FindAsync(card.CardId);
        if (tag is not null)
        {
            if (entry is null) _db.CardJpTags.Add(new CardJpTag { CardId = card.CardId, TagId = tag.Id });
            else entry.TagId = tag.Id;
        }
        else if (entry is not null)
        {
            _db.CardJpTags.Remove(entry);
        }
        await _db.SaveChangesAsync();
    }

    private static Task NavigateToZoomAsync(JpCardItem card)
    {
        return Shell.Current.GoToAsync($"{nameof(CardexMobile.Pages.CardZoomPage)}" +
            $"?imageUrl={Uri.EscapeDataString(card.ImageUrl)}" +
            $"&name={Uri.EscapeDataString(card.Name)}" +
            $"&number={Uri.EscapeDataString(card.Number)}" +
            $"&rarity={Uri.EscapeDataString(card.Rarity ?? "")}");
    }

    public void RefreshCompletion()
    {
        var nonExcluded = Cards.Where(c => !c.IsExcluded).ToList();
        Total      = nonExcluded.Count;
        OwnedCount = nonExcluded.Count(c => c.IsOwned);
        OnPropertyChanged(nameof(CompletionText));
        OnPropertyChanged(nameof(CompletionRatio));
        OnPropertyChanged(nameof(AllOwned));
        OnPropertyChanged(nameof(ToggleAllLabel));
        OnPropertyChanged(nameof(FilteredCards));
        OnPropertyChanged(nameof(HasNoCards));
    }

    // Même logique que MainViewModel.ToggleAllOwnedAsync côté desktop : bascule toutes les cartes
    // du set (sauf celles exclues) d'un coup, une seule écriture DB.
    [RelayCommand]
    private async Task ToggleAllOwnedAsync()
    {
        if (Cards.Count == 0 || IsBusy) return;

        var targets = Cards.Where(c => !c.IsExcluded).ToList();
        var targetState = !AllOwned;

        if (targetState)
        {
            var existingIds = (await _db.OwnedJpCards
                .Where(o => o.SetId == SetId)
                .Select(o => o.CardId)
                .ToListAsync()).ToHashSet();

            foreach (var card in targets)
            {
                var wasOwned = card.Quantity > 0;
                if (!wasOwned) card.Quantity = 1;
                if (!existingIds.Contains(card.CardId))
                    _db.OwnedJpCards.Add(new OwnedJpCard { CardId = card.CardId, SetId = card.SetId, Quantity = card.Quantity });
            }
        }
        else
        {
            var toRemove = await _db.OwnedJpCards.Where(o => o.SetId == SetId).ToListAsync();
            _db.OwnedJpCards.RemoveRange(toRemove);
            foreach (var card in targets)
                card.Quantity = 0;
        }

        await _db.SaveChangesAsync();
        RefreshCompletion();
    }
}
