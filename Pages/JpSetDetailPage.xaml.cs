using CardexMobile.ViewModels;

namespace CardexMobile.Pages;

public partial class JpSetDetailPage : ContentPage
{
    private readonly JpSetDetailPageViewModel _vm;

    public JpSetDetailPage(JpSetDetailPageViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
    }

    // Toujours un rechargement complet (pas de garde sur Cards.Count) : ApplyQueryAttributes vide
    // déjà Cards à chaque navigation, cette page n'étant jamais réutilisée pour un autre set sans
    // navigation complète (contrairement à SetsPage, qui reste affichée en tant qu'onglet).
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_vm.Cards.Count == 0)
            await _vm.LoadAsync();
        else
            _vm.RefreshCompletion();
    }

    private async void OnCardImageTapped(object sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: JpCardItem card })
            await card.OpenHdCommand.ExecuteAsync(null);
    }

    private async void OnTagPillTapped(object sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: JpCardItem card }) return;

        if (!_vm.HasTags)
        {
            await DisplayAlert("No tags yet", "Create a tag first from the Tags section (burger menu).", "OK");
            return;
        }

        var options = _vm.Tags.Select(t => t.Name).Prepend("No tag").ToArray();
        var choice = await DisplayActionSheet("Set tag", "Cancel", null, options);
        if (string.IsNullOrEmpty(choice) || choice == "Cancel") return;

        card.SelectedTag = choice == "No tag" ? null : _vm.Tags.FirstOrDefault(t => t.Name == choice);
    }
}
