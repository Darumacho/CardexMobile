using System.Text.Json;
using System.Text.RegularExpressions;
using Cardex.Data;
using CardexMobile.Data;
using CardexMobile.Models;
using Microsoft.EntityFrameworkCore;

namespace CardexMobile.Services;

// Portage mobile de PokedexDataService (desktop, Services/PokedexDataService.cs) : référentiel
// Pokédex (Resources/Raw/pokedex.json, mêmes données que le desktop) + déverrouillage par possession
// de carte. Chargé une fois en mémoire au premier accès (FileSystem.OpenAppPackageFileAsync, pas de
// ressource embarquée .NET ici — convention mobile, voir TcgdexSeeder/DbInitializer).
public static class PokedexDataService
{
    private static List<PokedexEntry>? _entries;
    private static Dictionary<string, int>? _nameToNumber;
    private static readonly SemaphoreSlim LoadLock = new(1, 1);

    public static async Task<IReadOnlyList<PokedexEntry>> LoadAllAsync()
    {
        if (_entries is not null) return _entries;

        await LoadLock.WaitAsync();
        try
        {
            if (_entries is not null) return _entries;

            using var stream = await FileSystem.OpenAppPackageFileAsync("pokedex.json");
            using var reader = new StreamReader(stream);
            var json = await reader.ReadToEndAsync();
            _entries = JsonSerializer.Deserialize<List<PokedexEntry>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

            _nameToNumber = _entries.ToDictionary(e => NormalizeKey(e.Name), e => e.Number);
            return _entries;
        }
        finally
        {
            LoadLock.Release();
        }
    }

    // Numéro -> nombre total de cartes possédées de cette espèce — même logique best-effort que
    // desktop (voir Cardwatcher/Services/PokedexDataService.cs pour le détail des choix de matching).
    public static async Task<Dictionary<int, int>> GetOwnedCountsAsync(MobileAppDbContext db)
    {
        await LoadAllAsync();
        var nameToNumber = _nameToNumber!;

        var ownedCards = await db.OwnedCards
            .Where(o => o.Quantity > 0)
            .Join(db.CachedCards, o => o.CardId, c => c.CardId, (o, c) => new { c.Name, c.Supertype, o.Quantity })
            .Where(x => x.Supertype == "Pokémon" || x.Supertype == null)
            .Select(x => new { x.Name, x.Quantity })
            .ToListAsync();

        var counts = new Dictionary<int, int>();
        foreach (var card in ownedCards)
        {
            foreach (var candidate in CandidateSpeciesNames(card.Name))
            {
                if (nameToNumber.TryGetValue(NormalizeKey(candidate), out var number))
                    counts[number] = counts.GetValueOrDefault(number) + card.Quantity;
            }
        }
        return counts;
    }

    private static IEnumerable<string> CandidateSpeciesNames(string cardName) =>
        cardName.Split(" & ", StringSplitOptions.TrimEntries).Select(StripGameplaySuffixesAndPrefixes);

    private static readonly Regex TrainerPossessivePrefix = new(@"^[A-Za-z][A-Za-z]*['’]s\s+", RegexOptions.Compiled);

    private static readonly string[] Prefixes =
    [
        "Mega ", "Shining ", "Radiant ", "Ancient ", "Primal ", "Origin Forme ",
        "Alolan ", "Galarian ", "Hisuian ", "Paldean ", "Light ", "Dark ",
    ];

    private static readonly string[] Suffixes =
    [
        " Crowned Sword", " Crowned Shield", " VSTAR", " VMAX", " BREAK", " LEGEND", " Prime",
        " GX", "-GX", " EX", "-EX", " ex", " V", " SP", " Lv.X", " Star", " δ", " ☆",
    ];

    private static string StripGameplaySuffixesAndPrefixes(string name)
    {
        name = name.Trim();
        name = TrainerPossessivePrefix.Replace(name, "");

        foreach (var prefix in Prefixes)
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                name = name[prefix.Length..];

        foreach (var suffix in Suffixes)
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                name = name[..^suffix.Length];

        return name.Trim();
    }

    private static string NormalizeKey(string name) =>
        name.Trim().ToLowerInvariant().Replace(".", "").Replace("'", "").Replace("’", "").Replace(" ", "");
}
