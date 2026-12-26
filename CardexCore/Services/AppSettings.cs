using System.IO;
using System.Text.Json;

namespace Cardex.Services;

public class AppSettings
{
    public string? ApiKey { get; set; }
    public string CollectionBorderColor { get; set; } = "#3a7fc1";
    public bool ShowMyCollection { get; set; } = true;
    public bool ShowStats { get; set; } = true;
    public bool StatsTeamMode { get; set; } = false;
    // Inverse du défaut desktop (voir SetsPageViewModel.ShowSetIconInSearch) : mobile montre
    // l'artwork par défaut, cocher cette option bascule sur l'icône du set.
    public bool ShowSetIconInSearch { get; set; } = false;

    // Clé API Cardex fournie par l'utilisateur pour la synchro de collection (distincte de la clé
    // catalogue PokemonTcgService ci-dessus) — bookkeeping purement local, jamais envoyé dans le
    // JSON synchronisé.
    public string? CollectionSyncApiKey { get; set; }
    public DateTime? LastCollectionSyncAt { get; set; }
    public string? LastCollectionSyncOrigin { get; set; }

    // Langues suivies pour le décompte de collection (voir LanguageCatalog). Anglais toujours
    // présent par défaut ; au-delà d'une langue, le compteur d'exemplaires d'une carte devient un
    // select par langue plutôt qu'un simple +/-. Même réglage que côté desktop (settings.json
    // séparés, pas partagés).
    public List<string> TrackedLanguages { get; set; } = new() { "EN" };

    // Catalogue affiché par l'onglet Sets (EN par défaut) — étape 1, consultation seule (port du
    // desktop Cardwatcher, voir project_japanese_sets). Basculé depuis le burger menu
    // (AppShell.OnCatalogLanguageMenuItemClicked) via ToggleJapaneseCatalog ci-dessous, jamais en
    // écrivant directement la propriété, pour que SetsPage puisse réagir même si déjà affichée.
    public bool JapaneseCatalog { get; set; } = false;

    public event Action? JapaneseCatalogChanged;

    public void ToggleJapaneseCatalog()
    {
        JapaneseCatalog = !JapaneseCatalog;
        Save();
        JapaneseCatalogChanged?.Invoke();
    }

    // Port du réglage desktop ShowJapaneseNativeNames (voir project_japanese_sets) : par défaut, les
    // noms de sets/cartes affichés sont la traduction anglaise fournie par l'API Cardex (NameEn)
    // quand elle existe — cette option force l'affichage du nom natif japonais à la place. Changé
    // via SetShowJapaneseNativeNames (pas un setter direct) pour que les pages déjà affichées
    // puissent se recharger, même changement de page sans navigation complète (voir
    // JapaneseCatalogChanged ci-dessus).
    public bool ShowJapaneseNativeNames { get; set; } = false;

    // Protège JpOwnershipMigration.RunAsync (Data/JpOwnershipMigration.cs) : certaines cartes JP ont
    // été possédées via OwnedCards (EN) au lieu de OwnedJpCards par le passé (voir incident
    // 2026-12-26) — migré une fois pour toutes par installation plutôt qu'à chaque démarrage.
    public bool JpOwnershipMigrated { get; set; } = false;

    public event Action? ShowJapaneseNativeNamesChanged;

    public void SetShowJapaneseNativeNames(bool value)
    {
        ShowJapaneseNativeNames = value;
        Save();
        ShowJapaneseNativeNamesChanged?.Invoke();
    }

    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Cardex", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), _json) ?? new();
        }
        catch { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, _json));
        }
        catch { }
    }
}
