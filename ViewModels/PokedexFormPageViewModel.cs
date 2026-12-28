using CardexMobile.Models;
using CardexMobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CardexMobile.ViewModels;

// Sous-écran d'une forme alternative (Méga/régionale/Gigamax...), ouvert depuis "Other Forms" sur
// PokedexDetailPage — équivalent mobile de PokedexFormWindow côté desktop. Pas de notion de
// possession (les formes ne sont pas suivies individuellement dans la collection), pas d'évolution
// ni de sous-formes imbriquées.
public partial class PokedexFormPageViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _displayNumber = "";
    [ObservableProperty] private ImageSource? _artwork;
    [ObservableProperty] private string _heightText = "";
    [ObservableProperty] private string _weightText = "";
    [ObservableProperty] private IReadOnlyList<string> _typeIconFiles = [];
    [ObservableProperty] private IReadOnlyList<PokedexAbility> _abilities = [];
    [ObservableProperty] private IReadOnlyList<PokedexStatRow> _statRows = [];
    [ObservableProperty] private string? _description;
    [ObservableProperty] private bool _hasDescription;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("form", out var raw) && raw is PokedexForm form)
            Load(form);
    }

    private void Load(PokedexForm form)
    {
        Name = form.Name;
        DisplayNumber = $"#{form.Number}";
        Artwork = ImageSource.FromUri(new Uri(form.ArtworkUrl));
        HeightText = $"{form.HeightDm / 10.0:0.0} m";
        WeightText = $"{form.WeightHg / 10.0:0.0} kg";
        TypeIconFiles = PokedexStatsHelper.BuildTypeIconFiles(form.Types);
        Abilities = form.Abilities;
        StatRows = PokedexStatsHelper.BuildStatRows(form.Hp, form.Attack, form.Defense, form.SpAttack, form.SpDefense, form.Speed);
        Description = form.Description;
        HasDescription = form.HasDescription;
    }
}
