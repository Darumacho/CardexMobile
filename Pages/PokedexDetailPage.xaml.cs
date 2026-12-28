using CardexMobile.Models;
using CardexMobile.ViewModels;

namespace CardexMobile.Pages;

public partial class PokedexDetailPage : ContentPage
{
    private readonly PokedexDetailPageViewModel _vm;

    public PokedexDetailPage(PokedexDetailPageViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }

    private void OnDescriptionTabTapped(object sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PokedexFlavorText flavor })
            _vm.SelectDescriptionCommand.Execute(flavor);
    }

    private void OnGenSpritesTabTapped(object sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PokedexGenSpriteTab tab })
            _vm.SelectGenSpritesCommand.Execute(tab);
    }

    // Navigue vers la même page avec un nouveau numéro (push Shell classique) — contrairement au
    // desktop qui réutilise la même fenêtre/volet, chaque Pokémon de la chaîne d'évolution devient
    // un nouvel écran empilé, retour via le bouton back standard.
    private async void OnEvolutionRowTapped(object sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: PokedexEvolutionRow row }) return;
        if (row.IsCurrent) return;
        await Shell.Current.GoToAsync($"{nameof(PokedexDetailPage)}?number={row.Number}");
    }

    // Les formes alternatives (Méga/régionales/Gigamax) n'ont pas de numéro global exploitable (ce
    // sont des ids PokeAPI, pas des numéros de Pokédex national) — l'objet complet est passé en
    // paramètre de navigation plutôt qu'un numéro à relookup (même pattern que
    // LanguageBreakdownPageViewModel côté carte, voir rapport d'exploration CardexMobile).
    private async void OnFormTapped(object sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: PokedexForm form }) return;
        await Shell.Current.GoToAsync(nameof(PokedexFormPage), new Dictionary<string, object> { ["form"] = form });
    }
}
