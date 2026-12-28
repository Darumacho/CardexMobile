using Cardex.Services;
using CardexMobile.Pages;
using CardexMobile.ViewModels;

namespace CardexMobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(nameof(SetDetailPage), typeof(SetDetailPage));
        Routing.RegisterRoute(nameof(CardZoomPage), typeof(CardZoomPage));
        Routing.RegisterRoute(nameof(LanguageBreakdownPage), typeof(LanguageBreakdownPage));
        Routing.RegisterRoute(nameof(JpSetDetailPage), typeof(JpSetDetailPage));
        Routing.RegisterRoute(nameof(PokedexDetailPage), typeof(PokedexDetailPage));
        Routing.RegisterRoute(nameof(PokedexFormPage), typeof(PokedexFormPage));

        var settings = IPlatformApplication.Current?.Services.GetService<AppSettings>();
        if (settings is not null)
            CatalogLanguageMenuItem.Text = settings.JapaneseCatalog
                ? "Switch to English sets" : "Switch to Japanese sets";
    }

    // Toggle de catalogue (étape 1, consultation seule — voir project_japanese_sets côté desktop) :
    // bascule AppSettings.JapaneseCatalog, SetsPage réagit via JapaneseCatalogChanged (abonnement
    // dans son constructeur) qu'elle soit déjà affichée ou revisitée plus tard.
    private void OnCatalogLanguageMenuItemClicked(object? sender, EventArgs e)
    {
        var settings = IPlatformApplication.Current?.Services.GetService<AppSettings>();
        if (settings is null) return;
        settings.ToggleJapaneseCatalog();
        CatalogLanguageMenuItem.Text = settings.JapaneseCatalog
            ? "Switch to English sets" : "Switch to Japanese sets";
    }

    // Action directe depuis le burger menu (pas de navigation vers une page) — réutilise
    // SettingsPageViewModel.SyncNowCommand (même logique d'avertissement/push que sur la page
    // Settings) plutôt que de dupliquer l'appel réseau ici. Résolu depuis le conteneur DI racine
    // car le Shell lui-même n'a pas de ViewModel/scope dédié.
    private async void OnSyncMenuItemClicked(object? sender, EventArgs e)
    {
        var vm = IPlatformApplication.Current?.Services.GetService<SettingsPageViewModel>();
        if (vm is null) return;
        await vm.SyncNowCommand.ExecuteAsync(null);
    }
}
