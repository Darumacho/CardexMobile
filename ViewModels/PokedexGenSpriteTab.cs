using CardexMobile.Models;
using CardexMobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CardexMobile.ViewModels;

// Un onglet de génération dans le cadre "Game Sprites" (voir PokedexDetailPage.xaml) — enveloppe
// PokedexGenSprites (données brutes, chemins Raw relatifs) avec des ImageSource chargées à la
// demande (voir PokedexSpriteCache.GetByPathAsync), uniquement quand cet onglet devient sélectionné
// (pas tout chargé d'un coup pour les 9 générations à l'ouverture de la page).
public partial class PokedexGenSpriteTab : ObservableObject
{
    public PokedexGenSprites Data { get; }
    public string Generation => Data.Generation;
    public bool HasFront => Data.HasFront;
    public bool HasBack => Data.HasBack;
    public bool HasFrontShiny => Data.HasFrontShiny;
    public bool HasBackShiny => Data.HasBackShiny;

    [ObservableProperty] private ImageSource? _frontImage;
    [ObservableProperty] private ImageSource? _backImage;
    [ObservableProperty] private ImageSource? _frontShinyImage;
    [ObservableProperty] private ImageSource? _backShinyImage;

    private bool _loaded;

    public PokedexGenSpriteTab(PokedexGenSprites data)
    {
        Data = data;
    }

    public async Task EnsureLoadedAsync()
    {
        if (_loaded) return;
        _loaded = true;
        FrontImage = await PokedexSpriteCache.GetByPathAsync(Data.Front);
        BackImage = await PokedexSpriteCache.GetByPathAsync(Data.Back);
        FrontShinyImage = await PokedexSpriteCache.GetByPathAsync(Data.FrontShiny);
        BackShinyImage = await PokedexSpriteCache.GetByPathAsync(Data.BackShiny);
    }
}
