using CardexMobile.ViewModels;

namespace CardexMobile.Pages;

public partial class PokedexPage : ContentPage
{
    private readonly PokedexPageViewModel _vm;

    public PokedexPage(PokedexPageViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_vm.Entries.Count == 0)
            await _vm.LoadAsync();
    }

    private async void OnEntryTapped(object sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: PokedexGridItem item }) return;
        await Shell.Current.GoToAsync($"{nameof(PokedexDetailPage)}?number={item.Number}");
    }

    private void OnFilterChipTapped(object sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PokedexFilterOption option })
            option.IsSelected = !option.IsSelected;
    }
}
