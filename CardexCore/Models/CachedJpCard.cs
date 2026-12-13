using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Même rôle que CachedCard pour le catalogue japonais (étape 1, consultation seule) — pas de prix
// (Cardmarket/TCGPlayer n'existent pas pour le marché japonais) ni Subtypes/Source côté API pour
// l'instant. NameEn est fourni directement par l'API Cardex.
public class CachedJpCard
{
    [Key] public string CardId { get; set; } = "";
    public string SetId { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Number { get; set; } = "";
    public string? ImageSmall { get; set; }
    public string? ImageLarge { get; set; }
    public string? Rarity { get; set; }
    public string? Supertype { get; set; }
    public string? Types { get; set; }
    public int SortOrder { get; set; }
}
