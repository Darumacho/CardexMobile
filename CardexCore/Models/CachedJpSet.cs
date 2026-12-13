using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Catalogue japonais (étape 1 : consultation seule — port du desktop Cardwatcher, voir
// project_japanese_sets côté desktop). Table séparée de CachedSet plutôt qu'une réutilisation avec
// Source="jp" : certains SetId JP sont identiques à des SetId EN (ex. "neo1" pour Neo Genesis),
// mieux vaut ne jamais dépendre de l'unicité des SetId entre les deux catalogues.
public class CachedJpSet
{
    [Key] public string SetId { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Series { get; set; } = "";
    public int Total { get; set; }
    public string ReleaseDate { get; set; } = "";
    public string LogoUrl { get; set; } = "";
    public string SymbolUrl { get; set; } = "";
    public DateTime CachedAt { get; set; }
    public bool StandardLegal { get; set; }
    public bool ExpandedLegal { get; set; }
}
