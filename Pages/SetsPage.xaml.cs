using Cardex.Services;
using CardexMobile.Data;
using CardexMobile.ViewModels;
using CommunityToolkit.Maui.Alerts;

namespace CardexMobile.Pages;

public partial class SetsPage : ContentPage
{
    private readonly SetsPageViewModel _vm;
    private readonly AppSettings _settings;
    private readonly MobileAppDbContext _db;
    private readonly DbInitializer _dbInit;
    private bool _syncPromptChecked;

    // Reflète le dernier catalogue effectivement chargé dans _vm.Groups — pas juste
    // _settings.JapaneseCatalog, pour détecter un changement même si OnAppearing n'a pas eu
    // l'occasion de se redéclencher entre-temps (voir OnCatalogLanguageChanged).
    private bool _loadedJapanese;

    // Même logique que _loadedJapanese, pour ShowJapaneseNativeNames (voir OnShowJapaneseNativeNamesChanged) :
    // sans ça, revenir sur cette page après avoir juste basculé l'option dans Settings (langue du
    // catalogue inchangée) ne redéclencherait qu'un RefreshCountsAsync, qui ne reconstruit pas les noms.
    private bool _loadedNativeNames;

    public SetsPage(SetsPageViewModel vm, AppSettings settings, MobileAppDbContext db, DbInitializer dbInit)
    {
        InitializeComponent();
        _vm = vm;
        _settings = settings;
        _db = db;
        _dbInit = dbInit;
        BindingContext = vm;

        // Le burger menu peut basculer la langue pendant que cette page est déjà affichée (un
        // MenuItem ne déclenche ni OnDisappearing ni OnAppearing) — sans cet abonnement, le
        // catalogue resterait affiché dans l'ancienne langue jusqu'à une navigation complète.
        _settings.JapaneseCatalogChanged += OnCatalogLanguageChanged;
        _settings.ShowJapaneseNativeNamesChanged += OnShowJapaneseNativeNamesChanged;
    }

    private void OnCatalogLanguageChanged()
    {
        Title = _settings.JapaneseCatalog ? "Sets (JP)" : "Sets";
        if (Shell.Current?.CurrentPage == this)
            _ = ReloadForCurrentLanguageAsync();
    }

    private void OnShowJapaneseNativeNamesChanged()
    {
        if (_settings.JapaneseCatalog && Shell.Current?.CurrentPage == this)
            _ = ReloadForCurrentLanguageAsync();
    }

    private async Task ReloadForCurrentLanguageAsync()
    {
        _loadedJapanese = _settings.JapaneseCatalog;
        _loadedNativeNames = _settings.ShowJapaneseNativeNames;
        await _vm.LoadAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        Title = _settings.JapaneseCatalog ? "Sets (JP)" : "Sets";
        if (_vm.Groups.Count == 0 || _loadedJapanese != _settings.JapaneseCatalog ||
            (_settings.JapaneseCatalog && _loadedNativeNames != _settings.ShowJapaneseNativeNames))
            await ReloadForCurrentLanguageAsync();
        else
            await _vm.RefreshCountsAsync();

        // Une seule fois par session, sur le premier écran affiché — Shell.Current n'est pas
        // garanti disponible plus tôt (démarrage de l'app, voir DbInitializer). Voir incident
        // 2026-10-15 : plus jamais appliqué sans confirmation explicite.
        if (!_syncPromptChecked)
        {
            _syncPromptChecked = true;
            _ = CheckPendingSyncAsync();
        }
    }

    private async Task CheckPendingSyncAsync()
    {
        var apiKey = _settings.CollectionSyncApiKey?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey)) return;

        try
        {
            await _dbInit.ReadyTask;
            var syncService = new CollectionSyncService(_db, _settings, apiKey);
            var remote = await syncService.FetchRemoteStateAsync();
            if (remote is null || remote.Origin == "mobile") return;

            var remoteUpdatedAt = DateTime.Parse(remote.UpdatedAt, null, System.Globalization.DateTimeStyles.RoundtripKind);
            if (_settings.LastCollectionSyncAt is { } lastKnown && remoteUpdatedAt <= lastKnown) return;

            var ownedCount = CollectionSyncService.CountOwnedCards(remote.CollectionJson);

            var confirmed = await Shell.Current.DisplayAlert(
                "Sync available",
                $"A sync from {remote.Origin} is available, from {remoteUpdatedAt.ToLocalTime():dd/MM/yyyy HH:mm} " +
                $"({ownedCount} owned card(s)).\n\n" +
                "Import it now? Your current local collection will be backed up first, just in case.",
                "Import", "Not now");
            if (!confirmed) return;

            var backupPath = await BackupLocalCollectionBeforeSyncAsync(syncService);

            await syncService.ApplyCollectionJsonAsync(remote.CollectionJson);
            _settings.LastCollectionSyncAt = remoteUpdatedAt;
            _settings.LastCollectionSyncOrigin = remote.Origin;
            _settings.Save();

            await _vm.LoadAsync();
            _ = Toast.Make($"Collection synced from {remote.Origin} (backup saved).").Show();
            System.Diagnostics.Debug.WriteLine($"Pre-sync backup saved to {backupPath}");
        }
        catch { /* best-effort, ne doit jamais bloquer l'app */ }
    }

    private static async Task<string> BackupLocalCollectionBeforeSyncAsync(CollectionSyncService syncService)
    {
        var folder = Path.Combine(FileSystem.AppDataDirectory, "SyncBackups");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"pre_sync_{DateTime.Now:yyyyMMdd_HHmmss}.json");
        var json = await syncService.BuildCollectionJsonAsync();
        await File.WriteAllTextAsync(path, json);
        return path;
    }

    private async void OnSetItemTapped(object sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: SetItem set }) return;

        var route = set.IsJapanese ? nameof(JpSetDetailPage) : nameof(SetDetailPage);
        await Shell.Current.GoToAsync($"{route}?setId={set.SetId}&setName={Uri.EscapeDataString(set.Name)}");
    }
}
