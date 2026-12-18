using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace Cardex.Services;

// Port du service desktop (Cardwatcher/Services/CardexApiService.cs) — utilisé ici uniquement par
// le bouton "reload set" (SetDetailPageViewModel.RefreshSetAsync), pas pour la découverte/
// comblement en tâche de fond comme sur desktop. Best-effort uniquement : aucune donnée locale
// n'est jamais écrasée avant confirmation du succès côté appelant.
public class CardexApiService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public CardexApiService(string apiKey)
    {
        // Le AAAA de cardex-api.dev pointe vers une IPv6 injoignable (bug DNS côté hébergement,
        // voir NOTE_CARDEX_API_IPV6.md sur le repo desktop) — sur un réseau avec IPv6 actif,
        // laisser le résolveur par défaut choisir fait pendre chaque nouvelle connexion ~75s avant
        // de retomber sur IPv4. Même contournement que CollectionSyncService : forcer la résolution
        // en IPv4 + timeout court, en attendant la correction DNS côté hébergement.
        //
        // Repli obligatoire (voir incident 2026-12-18 : catalogue JP inchargeable malgré une clé API
        // valide) : sur certains réseaux/résolveurs (DNS restrictif, VPN, etc.), la requête DNS A-only
        // explicite échoue complètement (aucune adresse IPv4 renvoyée) alors que la résolution par
        // défaut du système fonctionne très bien — sans repli, ça fait échouer silencieusement TOUS
        // les appels à cette API (capturés par les try/catch vides plus bas), peu importe la clé.
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, cancellationToken) =>
            {
                try
                {
                    var addresses = await Dns.GetHostAddressesAsync(
                        context.DnsEndPoint.Host, AddressFamily.InterNetwork, cancellationToken);
                    if (addresses.Length == 0) throw new SocketException((int)SocketError.HostNotFound);

                    var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    try
                    {
                        await socket.ConnectAsync(new IPEndPoint(addresses[0], context.DnsEndPoint.Port), cancellationToken);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                }
                catch
                {
                    var fallback = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    try
                    {
                        await fallback.ConnectAsync(context.DnsEndPoint.Host, context.DnsEndPoint.Port, cancellationToken);
                        return new NetworkStream(fallback, ownsSocket: true);
                    }
                    catch
                    {
                        fallback.Dispose();
                        throw;
                    }
                }
            }
        };
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://cardex-api.dev/api/"),
            Timeout = TimeSpan.FromSeconds(10)
        };
        if (!string.IsNullOrEmpty(apiKey))
            _http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
    }

    public async Task<List<CardexApiSet>> GetSetsAsync()
    {
        try
        {
            var all = new List<CardexApiSet>();
            var page = 1;
            while (true)
            {
                var response = await GetWithRetryAsync($"sets?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiSet>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    // Pagine jusqu'à épuisement (certains sets dépassent les 250 de la première page).
    public async Task<List<CardexApiCard>> GetSetCardsAsync(string setId)
    {
        try
        {
            var all = new List<CardexApiCard>();
            var page = 1;
            while (true)
            {
                var response = await GetWithRetryAsync($"sets/{setId}/cards?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiCard>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    // Catalogue japonais (étape 1, consultation seule — port du desktop Cardwatcher). L'API renvoie
    // parfois 429 sous forte charge (clé catalogue partagée par tous les installs — voir incident
    // 2026-12-18 : "No sets found" malgré une clé valide, en fait un 429 jamais remonté car avalé par
    // le catch silencieux de l'appelant) ; GetWithRetryAsync absorbe ça avec un backoff plus patient,
    // et respecte Retry-After si le serveur le fournit plutôt que de deviner un délai fixe.
    private async Task<string> GetWithRetryAsync(string path, int maxAttempts = 6)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await _http.GetAsync(path);
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadAsStringAsync();

            if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < maxAttempts)
            {
                var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2 * attempt);
                await Task.Delay(delay);
                continue;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }
    }

    public async Task<List<CardexApiJpSet>> GetJpSetsAsync()
    {
        try
        {
            var all = new List<CardexApiJpSet>();
            var page = 1;
            while (true)
            {
                var response = await GetWithRetryAsync($"jp/sets?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiJpSet>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    public async Task<List<CardexApiJpCard>> GetJpSetCardsAsync(string setId)
    {
        try
        {
            var all = new List<CardexApiJpCard>();
            var page = 1;
            while (true)
            {
                var response = await GetWithRetryAsync($"jp/sets/{setId}/cards?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiJpCard>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    private record PagedResult<T>(List<T> Items, int TotalCount);
}

// NameEn nullable sur les deux records ci-dessous : l'API renvoie null pour une partie des sets/
// cartes, et System.Text.Json lève une exception de désérialisation sur un champ non-nullable
// recevant null (bug déjà rencontré et corrigé côté desktop, voir project_japanese_sets).
public record CardexApiJpSet(string Id, string Name, string? NameEn, string Series, int Total,
    string ReleaseDate, string? LogoUrl, string? SymbolUrl, bool StandardLegal, bool ExpandedLegal);

public record CardexApiJpCard(string Id, string SetId, string Name, string? NameEn, string Number,
    string? ImageSmall, string? ImageLarge, string? Rarity, string? Supertype, List<string>? Types);

public record CardexApiSet(string Id, string Name, string Series, int Total, string ReleaseDate,
    string? LogoUrl, string? SymbolUrl, bool StandardLegal, bool ExpandedLegal, string Source);

// PricesUpdatedAt délibérément absent : l'API renvoie ce champ dans des formats non-ISO8601
// incohérents selon les cartes, ce qui fait planter tout le JsonSerializer.Deserialize de la page
// concernée — l'appelant restampe plutôt la date à DateTime.UtcNow au moment de l'enregistrement.
public record CardexApiCard(string Id, string SetId, string Name, string Number, string? ImageSmall,
    string? ImageLarge, string? Rarity, string? Supertype, List<string>? Subtypes, List<string>? Types,
    string Source, decimal? CardmarketLowPrice, decimal? TcgplayerLowPrice, string? CardmarketUrl,
    string? TcgplayerUrl);
