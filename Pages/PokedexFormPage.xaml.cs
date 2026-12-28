using CardexMobile.ViewModels;

namespace CardexMobile.Pages;

public partial class PokedexFormPage : ContentPage
{
    public PokedexFormPage(PokedexFormPageViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
