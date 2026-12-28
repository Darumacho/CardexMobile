using System.Collections.Concurrent;

namespace CardexMobile.Services;

// Sprites du Pokédex (Resources/Raw/pokedex_sprites/{number}.png, copiés depuis
// Cardwatcher/Assets/PokedexSprites — mêmes fichiers que la version desktop) — même mécanisme que
// LocalPokemonSpriteCache (Raw + FileSystem.OpenAppPackageFileAsync), clé par numéro de Pokédex
// plutôt que par slug de nom de carte.
public static class PokedexSpriteCache
{
    private static readonly ConcurrentDictionary<int, byte[]?> Cache = new();

    public static async Task<ImageSource?> GetSpriteAsync(int number)
    {
        if (!Cache.TryGetValue(number, out var bytes))
        {
            bytes = await TryLoadAsync($"pokedex_sprites/{number}.png");
            Cache[number] = bytes;
        }

        return bytes is null ? null : ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    private static readonly ConcurrentDictionary<string, byte[]?> PathCache = new();

    // Sprites de jeu par génération (Resources/Raw/pokedex_gensprites/{number}/{gen}_{variant}.png) —
    // convertis en RGBA à la génération (voir embed_gen_sprites_mobile.py) : les PNG indexés basse
    // profondeur (2/4-bit, courants en génération I/II/III/V) ne se décodent pas de façon fiable via
    // un simple Image.Source="{url distante}" sur Android (rendu vide constaté en test). Clé = chemin
    // relatif complet plutôt que numéro seul, vu la variété de combinaisons génération/variante.
    public static async Task<ImageSource?> GetByPathAsync(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return null;

        if (relativePath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            relativePath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return ImageSource.FromUri(new Uri(relativePath));
        }

        if (!PathCache.TryGetValue(relativePath, out var bytes))
        {
            bytes = await TryLoadAsync(relativePath);
            PathCache[relativePath] = bytes;
        }

        return bytes is null ? null : ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    private static async Task<byte[]?> TryLoadAsync(string path)
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync(path);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            return memory.ToArray();
        }
        catch
        {
            return null;
        }
    }
}
