using System.Globalization;
using System.Text;
using Cardex.Models;
using Cardex.Services;
using CardexMobile.Data;
using Microsoft.EntityFrameworkCore;

namespace CardexMobile.Services;

// Port de MainViewModel.WriteCsvAsync (desktop) : même 4 modes (My Collection / Wanted /
// Duplicates / Missing), format CSV standard uniquement (pas de choix Cardmarket/TCGPlayer ni de
// filtre par set — v1 volontairement réduite, ajoutables plus tard si demandé). Couvre en plus les
// cartes JP (absentes du desktop), avec des colonnes prix/URL vides (pas de marché Cardmarket/
// TCGPlayer pour le catalogue japonais). La vraie différence avec desktop est l'écriture du
// fichier : Android (depuis l'API 29, "scoped storage") interdit d'écrire un chemin brut dans
// Downloads/, il faut passer par MediaStore (voir DownloadsFileWriter).
public enum CsvExportMode { Collection, Wanted, Duplicates, Missing }

public class CsvExportService
{
    private readonly MobileAppDbContext _db;
    private readonly PokemonTcgService _tcgService;
    private readonly AppSettings _settings;

    public CsvExportService(MobileAppDbContext db, PokemonTcgService tcgService, AppSettings settings)
    {
        _db = db;
        _tcgService = tcgService;
        _settings = settings;
    }

    // Retourne le nombre de cartes exportées (EN + JP), ou 0 si rien à exporter pour ce mode —
    // dans ce cas rien n'est écrit, même convention que côté desktop.
    public async Task<int> ExportAsync(CsvExportMode mode)
    {
        var (enCardIds, enQtyMap, enSetIds) = await SelectEnCardsAsync(mode);
        if (enSetIds.Count > 0) await CatalogGapFiller.EnsureCachedCardsAsync(_db, _tcgService, enSetIds);
        var enRows = await BuildEnRowsAsync(enCardIds, enQtyMap);

        var (jpCardIds, jpQtyMap, jpSetIds) = await SelectJpCardsAsync(mode);
        if (jpSetIds.Count > 0) await CatalogGapFiller.EnsureCachedJpCardsAsync(_db, jpSetIds);
        var jpRows = await BuildJpRowsAsync(jpCardIds, jpQtyMap);

        if (enRows.Count == 0 && jpRows.Count == 0) return 0;

        var csv = new StringBuilder();
        csv.AppendLine("Name,Set,Number,Rarity,Quantity,Cardmarket (€),TCGPlayer ($),Cardmarket URL,TCGPlayer URL");
        foreach (var row in enRows) csv.AppendLine(row);
        foreach (var row in jpRows) csv.AppendLine(row);

        var fileSuffix = mode switch
        {
            CsvExportMode.Wanted => "wanted",
            CsvExportMode.Duplicates => "duplicates",
            CsvExportMode.Missing => "missing",
            _ => "collection"
        };
        await DownloadsFileWriter.WriteAsync($"cardex_{fileSuffix}_{DateTime.Now:yyyyMMdd_HHmmss}.csv", "text/csv", csv.ToString());
        return enRows.Count + jpRows.Count;
    }

    // Les SetId retournés ici viennent directement des tables Owned/Wanted/Excluded (qui portent
    // toutes un SetId propre), jamais déduits de CachedCards — sans ça, une carte possédée dont le
    // set n'a encore jamais été mis en cache ne pourrait jamais être rattrapée par
    // CatalogGapFiller (son SetId serait justement introuvable là où on irait le chercher).
    private async Task<(List<string> CardIds, Dictionary<string, int> QtyMap, List<string> SetIds)> SelectEnCardsAsync(CsvExportMode mode)
    {
        if (mode == CsvExportMode.Wanted)
        {
            var wanted = await _db.WantedCards.ToListAsync();
            if (wanted.Count == 0) return ([], [], []);
            var cardIds = wanted.Select(w => w.CardId).ToList();
            var ownedQty = await _db.OwnedCards.Where(o => cardIds.Contains(o.CardId))
                .ToDictionaryAsync(o => o.CardId, o => o.Quantity);
            var qtyMap = cardIds.ToDictionary(id => id, id => ownedQty.GetValueOrDefault(id, 1));
            return (cardIds, qtyMap, wanted.Select(w => w.SetId).Distinct().ToList());
        }

        if (mode == CsvExportMode.Duplicates)
        {
            var dupes = await _db.OwnedCards.Where(o => o.Quantity > 1).ToListAsync();
            if (dupes.Count == 0) return ([], [], []);
            return (dupes.Select(o => o.CardId).ToList(),
                    dupes.ToDictionary(o => o.CardId, o => o.Quantity),
                    dupes.Select(o => o.SetId).Distinct().ToList());
        }

        if (mode == CsvExportMode.Missing)
        {
            // Mode Missing : les candidats viennent déjà de CachedCards — par construction, aucun
            // set "manquant du cache" à rattraper (il ne peut structurellement pas y en avoir).
            var ownedIds = (await _db.OwnedCards.Where(o => o.Quantity > 0).Select(o => o.CardId).ToListAsync()).ToHashSet();
            var excludedIds = (await _db.ExcludedCards.Select(e => e.CardId).ToListAsync()).ToHashSet();
            var missing = await _db.CachedCards
                .Where(c => !ownedIds.Contains(c.CardId) && !excludedIds.Contains(c.CardId))
                .Select(c => c.CardId)
                .ToListAsync();
            if (missing.Count == 0) return ([], [], []);
            return (missing, missing.ToDictionary(id => id, _ => 1), []);
        }

        var owned = await _db.OwnedCards.ToListAsync();
        if (owned.Count == 0) return ([], [], []);
        return (owned.Select(o => o.CardId).ToList(),
                owned.ToDictionary(o => o.CardId, o => o.Quantity),
                owned.Select(o => o.SetId).Distinct().ToList());
    }

    private async Task<(List<string> CardIds, Dictionary<string, int> QtyMap, List<string> SetIds)> SelectJpCardsAsync(CsvExportMode mode)
    {
        if (mode == CsvExportMode.Wanted)
        {
            var wanted = await _db.WantedJpCards.ToListAsync();
            if (wanted.Count == 0) return ([], [], []);
            var cardIds = wanted.Select(w => w.CardId).ToList();
            var ownedQty = await _db.OwnedJpCards.Where(o => cardIds.Contains(o.CardId))
                .ToDictionaryAsync(o => o.CardId, o => o.Quantity);
            var qtyMap = cardIds.ToDictionary(id => id, id => ownedQty.GetValueOrDefault(id, 1));
            return (cardIds, qtyMap, wanted.Select(w => w.SetId).Distinct().ToList());
        }

        if (mode == CsvExportMode.Duplicates)
        {
            var dupes = await _db.OwnedJpCards.Where(o => o.Quantity > 1).ToListAsync();
            if (dupes.Count == 0) return ([], [], []);
            return (dupes.Select(o => o.CardId).ToList(),
                    dupes.ToDictionary(o => o.CardId, o => o.Quantity),
                    dupes.Select(o => o.SetId).Distinct().ToList());
        }

        if (mode == CsvExportMode.Missing)
        {
            var ownedIds = (await _db.OwnedJpCards.Where(o => o.Quantity > 0).Select(o => o.CardId).ToListAsync()).ToHashSet();
            var excludedIds = (await _db.ExcludedJpCards.Select(e => e.CardId).ToListAsync()).ToHashSet();
            var missing = await _db.CachedJpCards
                .Where(c => !ownedIds.Contains(c.CardId) && !excludedIds.Contains(c.CardId))
                .Select(c => c.CardId)
                .ToListAsync();
            if (missing.Count == 0) return ([], [], []);
            return (missing, missing.ToDictionary(id => id, _ => 1), []);
        }

        var owned = await _db.OwnedJpCards.ToListAsync();
        if (owned.Count == 0) return ([], [], []);
        return (owned.Select(o => o.CardId).ToList(),
                owned.ToDictionary(o => o.CardId, o => o.Quantity),
                owned.Select(o => o.SetId).Distinct().ToList());
    }

    private async Task<List<string>> BuildEnRowsAsync(List<string> cardIds, Dictionary<string, int> qtyMap)
    {
        if (cardIds.Count == 0) return [];

        var cards = await _db.CachedCards.Where(c => cardIds.Contains(c.CardId)).ToDictionaryAsync(c => c.CardId);
        if (cards.Count == 0) return [];

        var setIds = cards.Values.Select(c => c.SetId).Distinct().ToList();
        var sets = await _db.CachedSets.Where(s => setIds.Contains(s.SetId))
            .ToDictionaryAsync(s => s.SetId, s => new { s.Name, s.ReleaseDate });

        var ordered = cards
            .OrderBy(kv => sets.TryGetValue(kv.Value.SetId, out var s) ? s.ReleaseDate : "")
            .ThenBy(kv => kv.Value.SetId)
            .ThenBy(kv => kv.Value.SortOrder)
            .ToList();

        return ordered.Select(kv =>
        {
            var (cardId, card) = kv;
            var qty = qtyMap.GetValueOrDefault(cardId, 0);
            var setName = sets.TryGetValue(card.SetId, out var s) ? s.Name : card.SetId;
            return string.Join(",",
                CsvEscape(card.Name),
                CsvEscape(setName),
                CsvEscape(card.Number),
                CsvEscape(card.Rarity ?? ""),
                qty,
                card.CmLow.HasValue ? card.CmLow.Value.ToString("F2", CultureInfo.InvariantCulture) : "",
                card.TcgLow.HasValue ? card.TcgLow.Value.ToString("F2", CultureInfo.InvariantCulture) : "",
                CsvEscape(card.CmUrl ?? ""),
                CsvEscape(card.TcgUrl ?? ""));
        }).ToList();
    }

    private async Task<List<string>> BuildJpRowsAsync(List<string> cardIds, Dictionary<string, int> qtyMap)
    {
        if (cardIds.Count == 0) return [];

        var cards = await _db.CachedJpCards.Where(c => cardIds.Contains(c.CardId)).ToDictionaryAsync(c => c.CardId);
        if (cards.Count == 0) return [];

        var setIds = cards.Values.Select(c => c.SetId).Distinct().ToList();
        var sets = await _db.CachedJpSets.Where(s => setIds.Contains(s.SetId))
            .ToDictionaryAsync(s => s.SetId, s => new { Name = ResolveJpName(s.Name, s.NameEn), s.ReleaseDate });

        var ordered = cards
            .OrderBy(kv => sets.TryGetValue(kv.Value.SetId, out var s) ? s.ReleaseDate : "")
            .ThenBy(kv => kv.Value.SetId)
            .ThenBy(kv => kv.Value.SortOrder)
            .ToList();

        return ordered.Select(kv =>
        {
            var (cardId, card) = kv;
            var qty = qtyMap.GetValueOrDefault(cardId, 0);
            var setName = sets.TryGetValue(card.SetId, out var s) ? s.Name : card.SetId;
            // Pas de marché Cardmarket/TCGPlayer pour le catalogue japonais — 4 dernières colonnes
            // toujours vides, cohérence de colonnes avec les lignes EN ci-dessus.
            return string.Join(",",
                CsvEscape(ResolveJpName(card.Name, card.NameEn)),
                CsvEscape(setName),
                CsvEscape(card.Number),
                CsvEscape(card.Rarity ?? ""),
                qty, "", "", "", "");
        }).ToList();
    }

    private string ResolveJpName(string nativeName, string? nameEn) =>
        _settings.ShowJapaneseNativeNames || string.IsNullOrEmpty(nameEn) ? nativeName : nameEn;

    private static string CsvEscape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
