namespace CardexMobile.Services;

// Une ligne du tableau de stats façon Bulbapedia — partagée entre PokedexDetailPageViewModel
// (espèce) et PokedexFormPageViewModel (forme alternative) : même formule que desktop (voir
// Cardwatcher/ViewModels/PokedexViewModel.cs), dupliquée plutôt que partagée via CardexCore (logique
// d'affichage pure, et CardexMobile doit rester indépendant du repo desktop — voir
// [[feedback_mobile_independent]]).
public record PokedexStatRow(string Label, int Value, int Min100, int Max100, double BarWidth, Color BarColor, bool IsTotal)
{
    public bool ShowBar => !IsTotal;
}

public static class PokedexStatsHelper
{
    private const double BarMaxWidth = 140.0;
    private const int StatCap = 255;

    public static IReadOnlyList<PokedexStatRow> BuildStatRows(int hp, int attack, int defense, int spAttack, int spDefense, int speed)
    {
        var rows = new List<PokedexStatRow>
        {
            BuildRow("HP", hp, isHp: true, Color.FromArgb("#FF5959")),
            BuildRow("Attack", attack, isHp: false, Color.FromArgb("#F5AC78")),
            BuildRow("Defense", defense, isHp: false, Color.FromArgb("#FAE078")),
            BuildRow("Sp. Atk", spAttack, isHp: false, Color.FromArgb("#9DB7F5")),
            BuildRow("Sp. Def", spDefense, isHp: false, Color.FromArgb("#A7DB8D")),
            BuildRow("Speed", speed, isHp: false, Color.FromArgb("#FA92B2")),
        };
        var total = hp + attack + defense + spAttack + spDefense + speed;
        rows.Add(new PokedexStatRow("Total", total, 0, 0, 0, Color.FromArgb("#8C8C8C"), IsTotal: true));
        return rows;
    }

    public static IReadOnlyList<string> BuildTypeIconFiles(IEnumerable<string> types) =>
        types.Select(t => $"type_{t.ToLowerInvariant()}.png").ToList();

    private static PokedexStatRow BuildRow(string label, int baseStat, bool isHp, Color color)
    {
        var (min, max) = isHp
            ? (2 * baseStat + 110, 2 * baseStat + 204)
            : ((int)Math.Floor((2 * baseStat + 5) * 0.9), (int)Math.Floor((2 * baseStat + 99) * 1.1));
        var width = Math.Min(1.0, baseStat / (double)StatCap) * BarMaxWidth;
        return new PokedexStatRow(label, baseStat, min, max, width, color, IsTotal: false);
    }
}
