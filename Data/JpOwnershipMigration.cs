using Cardex.Models;
using Cardex.Services;
using Microsoft.EntityFrameworkCore;

namespace CardexMobile.Data;

// Historique (voir incident 2026-12-26, même bug confirmé et corrigé côté desktop — voir
// Cardwatcher/App.xaml.cs FixJpOwnershipContaminationAsync) : des cartes JP ont été possédées via
// OwnedCards (EN) au lieu de OwnedJpCards par le passé, probablement par un chemin de code antérieur
// à la séparation complète EN/JP — invisibles de tout ce qui dépend de CachedCards (export CSV,
// Stats...) puisque leur SetId (ex. "PMCG1") n'existe tout simplement pas côté pokemontcg.io. Migre
// vers OwnedJpCards (ou supprime si déjà présent là-bas) une fois pour toutes, protégé par un flag
// settings. Suppose CachedSets déjà peuplé (donc appelé après le premier chargement de l'onglet
// Sets dans la session — voir CollectionPageViewModel.LoadEnglishAsync) ; sinon no-op, retenté au
// prochain appel.
public static class JpOwnershipMigration
{
    public static async Task RunAsync(MobileAppDbContext db, AppSettings settings)
    {
        if (settings.JpOwnershipMigrated) return;
        if (!await db.CachedSets.AnyAsync()) return;

        try
        {
            var orphans = await db.OwnedCards
                .Where(o => !db.CachedCards.Any(c => c.CardId == o.CardId) && !db.CachedSets.Any(s => s.SetId == o.SetId))
                .ToListAsync();

            if (orphans.Count > 0)
            {
                var setIds = orphans.Select(o => o.SetId).Distinct().ToList();
                await CatalogGapFiller.EnsureCachedJpCardsAsync(db, setIds);

                var orphanCardIds = orphans.Select(o => o.CardId).ToList();
                var confirmedJpCardIds = (await db.CachedJpCards
                    .Where(c => orphanCardIds.Contains(c.CardId))
                    .Select(c => c.CardId)
                    .ToListAsync()).ToHashSet();
                var existingJpOwned = (await db.OwnedJpCards.Select(o => o.CardId).ToListAsync()).ToHashSet();

                foreach (var orphan in orphans.Where(o => confirmedJpCardIds.Contains(o.CardId)))
                {
                    if (!existingJpOwned.Contains(orphan.CardId))
                        db.OwnedJpCards.Add(new OwnedJpCard
                        {
                            CardId = orphan.CardId, SetId = orphan.SetId, Quantity = orphan.Quantity,
                            IsHolo = orphan.IsHolo, OwnedAt = orphan.OwnedAt
                        });
                    db.OwnedCards.Remove(orphan);
                }
                await db.SaveChangesAsync();
            }

            settings.JpOwnershipMigrated = true;
            settings.Save();
        }
        catch
        {
            // best-effort : réseau down ou autre souci ponctuel — retenté au prochain lancement
            // (flag non posé tant que ça n'a pas réussi).
        }
    }
}
