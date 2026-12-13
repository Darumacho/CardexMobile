using Cardex.Models;
using Cardex.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CardexMobile.Data;

// Pendant de CatalogPreloader pour le catalogue japonais — ajouté après la découverte que le scan de
// carte JP (CardScanService.FindJpMatchesAsync) ne voit que les sets déjà visités via JpSetDetailPage
// (CachedJpCards ne se peuple que paresseusement) : une vraie carte possédée dans un set jamais
// ouvert (ex. "Typhlosion ex" de "Miracle of the Desert"/ADV2) restait totalement invisible du scan,
// même avec une lecture OCR parfaite. Précharge tous les sets JP pas encore en cache en tâche de
// fond, même motif que CatalogPreloader (fetch limité à 3 en simultané, écriture séquentielle).
public class JpCatalogPreloader
{
    private readonly IServiceProvider _services;
    private bool _started;

    public JpCatalogPreloader(IServiceProvider services) => _services = services;

    public void TriggerOnce()
    {
        if (_started) return;
        _started = true;
        _ = Task.Run(RunAsync);
    }

    private async Task RunAsync()
    {
        try
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MobileAppDbContext>();

            var apiKey = await LoadCardexApiKeyAsync();
            var cardexApi = new CardexApiService(apiKey);

            var allSets = await cardexApi.GetJpSetsAsync();
            var cachedSetIds = (await db.CachedJpCards.Select(c => c.SetId).Distinct().ToListAsync()).ToHashSet();
            var toLoad = allSets.Select(s => s.Id).Where(id => !cachedSetIds.Contains(id)).ToList();
            if (toLoad.Count == 0) return;

            using var sem = new SemaphoreSlim(3, 3);

            async Task<(string SetId, List<CardexApiJpCard>? Cards)> FetchAsync(string setId)
            {
                await sem.WaitAsync();
                try { return (setId, await cardexApi.GetJpSetCardsAsync(setId)); }
                catch { return (setId, null); }
                finally { sem.Release(); }
            }

            var fetchTasks = toLoad.Select(FetchAsync).ToList();

            foreach (var task in fetchTasks)
            {
                var (setId, cards) = await task;
                if (cards is null || cards.Count == 0) continue;
                // Un autre chemin (JpSetDetailPageViewModel, visite manuelle du set pendant que ce
                // préchargement tournait) a pu déjà remplir ce set entre-temps.
                if (await db.CachedJpCards.AnyAsync(c => c.SetId == setId)) continue;

                var order = 0;
                db.CachedJpCards.AddRange(cards.Select(c => new CachedJpCard
                {
                    CardId = c.Id, SetId = c.SetId, Name = c.Name, NameEn = c.NameEn ?? "",
                    Number = c.Number, ImageSmall = c.ImageSmall, ImageLarge = c.ImageLarge,
                    Rarity = c.Rarity, Supertype = c.Supertype,
                    Types = c.Types is { Count: > 0 } ? string.Join(", ", c.Types) : null,
                    SortOrder = order++
                }));

                try { await db.SaveChangesAsync(); }
                catch { db.ChangeTracker.Clear(); /* best-effort, retenté au prochain lancement */ }
            }
        }
        catch { /* best-effort : pas de réseau au démarrage, retenté au prochain lancement */ }
    }

    // Même motif que SetDetailPageViewModel.LoadCardexApiKeyAsync — intentionnellement dupliqué
    // plutôt que partagé (convention déjà établie dans ce projet pour ce genre de petit utilitaire).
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
