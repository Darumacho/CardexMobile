namespace CardexMobile.Models;

// Référentiel statique (Pokédex national complet, mêmes données que la version desktop — voir
// Resources/Raw/pokedex.json, copié depuis Cardwatcher/SeedData/pokedex.json, et
// project_japanese_sets_mobile pour le reste des conventions de données embarquées).
// GenerationSprites : contrairement au desktop (qui embarque les sprites gen VIII/IX convertis en
// PNG localement, WebP non décodable par WPF), ici TOUS les sprites restent des URLs distantes —
// Android décode nativement le WebP, donc pas besoin de conversion ni d'assets embarqués (voir
// fetch_gen_sprites_mobile.py, régénéré spécifiquement pour mobile avec les vraies URLs PokeAPI au
// lieu des chemins locaux desktop). Pas d'animation GIF ici (AnimatedX ignorés) : nice-to-have
// desktop uniquement, pas porté pour limiter le scope.
public record PokedexEntry(
    int Number,
    string Name,
    string Genus,
    List<PokedexFlavorText> Descriptions,
    List<string> Types,
    int HeightDm,
    int WeightHg,
    string? ArtworkUrl,
    int Hp,
    int Attack,
    int Defense,
    int SpAttack,
    int SpDefense,
    int Speed,
    List<PokedexAbility> Abilities,
    List<PokedexForm> Forms,
    PokedexEvolutionNode? EvolutionChain,
    List<PokedexGenSprites> GenerationSprites);

public record PokedexGenSprites(string Generation, string? Front, string? Back, string? FrontShiny, string? BackShiny)
{
    public bool HasFront => !string.IsNullOrEmpty(Front);
    public bool HasBack => !string.IsNullOrEmpty(Back);
    public bool HasFrontShiny => !string.IsNullOrEmpty(FrontShiny);
    public bool HasBackShiny => !string.IsNullOrEmpty(BackShiny);
}

public record PokedexAbility(string Name, bool IsHidden);

public record PokedexFlavorText(string Generation, string Text);

public record PokedexForm(
    int Number,
    string Name,
    List<string> Types,
    int HeightDm,
    int WeightHg,
    int Hp,
    int Attack,
    int Defense,
    int SpAttack,
    int SpDefense,
    int Speed,
    List<PokedexAbility> Abilities,
    string? Description)
{
    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public string ArtworkUrl => $"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/other/official-artwork/{Number}.png";
    public string SpriteUrl => $"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/{Number}.png";
}

public record PokedexEvolutionNode(int Number, string Name, string? Condition, List<PokedexEvolutionNode> Children);
