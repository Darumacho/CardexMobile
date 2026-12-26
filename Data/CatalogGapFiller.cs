using Cardex.Models;
using Cardex.Services;
using Microsoft.EntityFrameworkCore;

namespace CardexMobile.Data;

// Extrait de CollectionPageViewModel.EnsureCachedCardsForOwnedSetsAsync (2026-12-26) pour être
// réutilisé par toute fonctionnalité qui doit garantir que CachedCards/CachedJpCards couvre un
// ensemble de sets donné avant de faire des jointures dessus (CsvExportService, en plus de
// CollectionPageViewModel) — voir ce commentaire historique pour le détail du bug que ça corrige
// ("Lugia x10 jamais le plus collecté" : cartes possédées invisibles des jointures tant que leur
// set n'avait jamais été visité/préchargé).
public static class CatalogGapFiller
{
    public static async Task EnsureCachedCardsAsync(MobileAppDbContext db, PokemonTcgService tcgService, IEnumerable<string> setIds)
    {
        var cachedSetIds = (await db.CachedCards.Select(c => c.SetId).Distinct().ToListAsync()).ToHashSet();
        var missingSetIds = setIds.Distinct().Where(id => !cachedSetIds.Contains(id)).ToList();
        if (missingSetIds.Count == 0) return;

        foreach (var setId in missingSetIds)
        {
            try
            {
                // ReconcileAsync persiste déjà lui-même le fallback (voir son implémentation) — ne
                // pas le réajouter ici, sous peine de conflit de clé primaire au SaveChanges plus bas.
                var reconciled = await CompletionSeeder.ReconcileAsync(db, setId, []);
                if (reconciled is not null) continue;

                var apiCards = await tcgService.GetCardsAsync(setId);
                var order = 0;
                var newCached = apiCards.Select(c => new CachedCard
                {
                    CardId = c.Id, SetId = setId, Name = c.Name, Number = c.Number,
                    ImageSmall = c.Images.Small, ImageLarge = c.Images.Large,
                    Rarity = c.Rarity, SortOrder = order++, Supertype = c.Supertype,
                    CmLow  = c.Cardmarket?.Prices?.LowPrice,
                    TcgLow = c.Tcgplayer?.Prices?.Values.FirstOrDefault()?.Low,
                    CmUrl  = c.Cardmarket?.Url,
                    TcgUrl = c.Tcgplayer?.Url
                }).ToList();
                db.CachedCards.AddRange(newCached);
                await db.SaveChangesAsync();
            }
            catch
            {
                // best-effort : set indisponible/API down ou conflit ponctuel — ne doit pas faire
                // perdre le rattrapage des autres sets. Clear indispensable : sans ça, les entités
                // de CE set restent trackées "Added" malgré l'échec et referaient échouer le
                // SaveChanges du PROCHAIN set traité.
                db.ChangeTracker.Clear();
            }
        }
    }

    // Pendant JP de la méthode ci-dessus — pas de CompletionSeeder côté JP (pas de legacy
    // pokemontcg.io à fallback, un seul catalogue source : l'API Cardex).
    public static async Task EnsureCachedJpCardsAsync(MobileAppDbContext db, IEnumerable<string> setIds)
    {
        var cachedSetIds = (await db.CachedJpCards.Select(c => c.SetId).Distinct().ToListAsync()).ToHashSet();
        var missingSetIds = setIds.Distinct().Where(id => !cachedSetIds.Contains(id)).ToList();
        if (missingSetIds.Count == 0) return;

        var apiKey = await LoadCardexApiKeyAsync();
        var cardexApi = new CardexApiService(apiKey);

        foreach (var setId in missingSetIds)
        {
            try
            {
                var apiCards = await cardexApi.GetJpSetCardsAsync(setId);
                var order = 0;
                var newCached = apiCards.Select(c => new CachedJpCard
                {
                    CardId = c.Id, SetId = setId, Name = c.Name, NameEn = c.NameEn ?? "", Number = c.Number,
                    ImageSmall = c.ImageSmall, ImageLarge = c.ImageLarge, Rarity = c.Rarity,
                    Supertype = c.Supertype,
                    Types = c.Types is { Count: > 0 } ? string.Join(", ", c.Types) : null,
                    SortOrder = order++
                }).ToList();
                db.CachedJpCards.AddRange(newCached);
                await db.SaveChangesAsync();
            }
            catch
            {
                db.ChangeTracker.Clear();
            }
        }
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
}
