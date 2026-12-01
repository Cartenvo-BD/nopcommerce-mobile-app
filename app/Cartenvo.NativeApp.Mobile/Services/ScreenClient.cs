using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Cartenvo.Plugin.Misc.NativeApp.Screens;

namespace Cartenvo.NativeApp.Mobile.Services;

public enum ScreenSource
{
    /// <summary>Downloaded now.</summary>
    Network,
    /// <summary>The store answered 304: the saved copy is current.</summary>
    NotModified,
    /// <summary>The saved copy is younger than its ttlSeconds, so the store wasn't asked.</summary>
    Fresh,
    /// <summary>The store couldn't be reached; this is the last saved copy.</summary>
    Offline
}

public sealed record ScreenResult(ScreenDocument Document, ScreenSource Source);

/// <summary>A nopapp.error/1 answer (store closed, sign-in required, unknown screen).</summary>
public sealed class ScreenException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;

    public string Code { get; } = code;
}

/// <summary>
/// GET /app/v1/screens/{screen}, with the customer cookie, If-None-Match revalidation and a saved copy per screen
/// for offline start.
/// </summary>
public sealed class ScreenClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new TolerantBlockListConverter() }
    };

    private readonly HttpClient _http;
    private readonly string _cacheFolder = Path.Combine(FileSystem.CacheDirectory, "screens");

    public ScreenClient(StoreConfig store)
    {
        Store = store;
        Cookies = new CookieContainer();
        WebCookieBridge.FromWebView(Cookies, store.StoreUrl);
        var handler = new HttpClientHandler
        {
            CookieContainer = Cookies,
            UseCookies = true,
            AllowAutoRedirect = false,
            ServerCertificateCustomValidationCallback = (request, _, _, errors) => DevCertificates.Validate(request, errors)
        };
        _http = new HttpClient(handler)
        {
            BaseAddress = store.StoreUrl,
            Timeout = TimeSpan.FromSeconds(20)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(StoreConfig.UserAgentToken);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        Directory.CreateDirectory(_cacheFolder);
    }

    public StoreConfig Store { get; }

    /// <summary>The app's copy of the store cookies; see <see cref="WebCookieBridge"/>.</summary>
    public CookieContainer Cookies { get; }

    /// <param name="query">The screen's parameters, already escaped ("id=5", "q=red%20shoes&amp;orderby=10").</param>
    /// <param name="cache">
    /// Keep a saved copy for offline start and revalidation. Off for search results and later pages of a product
    /// grid, which are rarely asked for twice.
    /// </param>
    public async Task<ScreenResult> GetAsync(string screen, bool force = false, CancellationToken cancellationToken = default,
        string? query = null, bool cache = true)
    {
        var cacheFile = cache ? Path.Combine(_cacheFolder, CacheName(screen, query)) : null;
        var cached = cacheFile == null ? null : await ReadCacheAsync(cacheFile);
        if (cached != null && !force && File.GetLastWriteTimeUtc(cacheFile!).AddSeconds(cached.TtlSeconds) > DateTime.UtcNow)
            return new ScreenResult(cached, ScreenSource.Fresh);

        var path = $"app/v1/screens/{Uri.EscapeDataString(screen)}" + (string.IsNullOrEmpty(query) ? "" : "?" + query);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (cached?.Etag is { Length: > 0 } etag && EntityTagHeaderValue.TryParse(etag, out var tag))
            request.Headers.IfNoneMatch.Add(tag);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && cached != null)
        {
            return new ScreenResult(cached!, ScreenSource.Offline);
        }

        using (response)
        {
            WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);

            if (response.StatusCode == HttpStatusCode.NotModified && cached != null)
            {
                File.SetLastWriteTimeUtc(cacheFile!, DateTime.UtcNow);
                return new ScreenResult(cached, ScreenSource.NotModified);
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var error = TryParse<ErrorDocument>(body);
                throw new ScreenException((int)response.StatusCode, error?.Code ?? "http_" + (int)response.StatusCode,
                    error?.Message ?? $"The store answered {(int)response.StatusCode}.");
            }

            var document = TryParse<ScreenDocument>(body)
                ?? throw new ScreenException((int)response.StatusCode, "bad_document", "The store sent a screen this app can't read.");
            if (document.Schema != SchemaIds.Screen)
                throw new ScreenException((int)response.StatusCode, "unsupported_schema", $"This app reads {SchemaIds.Screen}, the store sent {document.Schema}.");
            if (cacheFile != null)
                await File.WriteAllTextAsync(cacheFile, body, cancellationToken);
            return new ScreenResult(document, ScreenSource.Network);
        }
    }

    /// <summary>
    /// GET /app/v1/search/suggest?q=…: what the store's search box would suggest for these words. Empty when the
    /// store can't be reached: suggestions are a convenience, the search itself still works.
    /// </summary>
    public async Task<SuggestDocument> SuggestAsync(string words, CancellationToken cancellationToken = default)
    {
        var empty = new SuggestDocument(SchemaIds.Suggest, words, [], false);
        try
        {
            using var response = await _http.GetAsync($"app/v1/search/suggest?q={Uri.EscapeDataString(words)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return empty;
            var found = TryParse<SuggestDocument>(await response.Content.ReadAsStringAsync(cancellationToken));
            return found is { Schema: SchemaIds.Suggest, Items: not null } ? found : empty;
        }
        catch (HttpRequestException)
        {
            return empty;
        }
    }

    /// <summary>
    /// GET /app/v1/cart: the cart count the website's header shows, for the customer the web view is signed in as.
    /// Null when the store can't be reached (the badge keeps its last number).
    /// </summary>
    public async Task<int?> CartCountAsync(CancellationToken cancellationToken = default)
    {
        // The web view may have just made or changed the customer (first page, sign-in).
        WebCookieBridge.FromWebView(Cookies, Store.StoreUrl);
        try
        {
            using var response = await _http.GetAsync("app/v1/cart", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;
            return TryParse<CartDocument>(await response.Content.ReadAsStringAsync(cancellationToken)) is { Schema: SchemaIds.Cart } cart
                ? cart.Count : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private static string CacheName(string screen, string? query)
    {
        if (string.IsNullOrEmpty(query))
            return screen + ".json";
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(query));
        return $"{screen}-{Convert.ToHexString(hash, 0, 8)}.json";
    }

    /// <summary>
    /// GET /app/v1/barcode?code=…: the product a scanned barcode belongs to, or null when no product in the store
    /// has it. Not cached: stock and visibility change.
    /// </summary>
    public async Task<LookupDocument?> LookupAsync(string code, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync($"app/v1/barcode?code={Uri.EscapeDataString(code)}", cancellationToken);
        WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return TryParse<LookupDocument>(body) is { Schema: SchemaIds.Lookup } found ? found
                : throw new ScreenException((int)response.StatusCode, "bad_document", "The store sent an answer this app can't read.");
        }

        var error = TryParse<ErrorDocument>(body);
        if (response.StatusCode == HttpStatusCode.NotFound && error?.Code == "not_found")
            return null;
        throw new ScreenException((int)response.StatusCode, error?.Code ?? "http_" + (int)response.StatusCode,
            error?.Message ?? $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>
    /// POST /app/v1/newsletter: signs the address up for the store's newsletter, as the website's newsletter box does.
    /// The store's message comes back either way (a wrong address, a confirmation email sent).
    /// </summary>
    public async Task<NewsletterResult> SubscribeAsync(string email, CancellationToken cancellationToken = default)
    {
        WebCookieBridge.FromWebView(Cookies, Store.StoreUrl);
        using var content = new StringContent(JsonSerializer.Serialize(new NewsletterSignup(email), Json),
            System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync("app/v1/newsletter", content, cancellationToken);
        WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.IsSuccessStatusCode && TryParse<NewsletterResult>(body) is { Schema: SchemaIds.Newsletter } result)
            return result;
        var error = TryParse<ErrorDocument>(body);
        return new NewsletterResult(SchemaIds.Newsletter, false, error?.Message ?? $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>POST /app/v1/devices: this phone's push token now belongs to the customer behind the cookie.</summary>
    public async Task RegisterDeviceAsync(string token, string platform, CancellationToken cancellationToken = default)
    {
        using var content = new StringContent(JsonSerializer.Serialize(new DeviceRegistration(token, platform), Json),
            System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync("app/v1/devices", content, cancellationToken);
        WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);
        if (response.IsSuccessStatusCode)
            return;
        var error = TryParse<ErrorDocument>(await response.Content.ReadAsStringAsync(cancellationToken));
        throw new ScreenException((int)response.StatusCode, error?.Code ?? "http_" + (int)response.StatusCode,
            error?.Message ?? $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>
    /// GET /app/v1/route?url=…: what to show for a store link the app was opened with. Null when the store says the
    /// link stays in the browser (admin area, downloads).
    /// </summary>
    public async Task<Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction?> RouteAsync(Uri link, CancellationToken cancellationToken = default)
    {
        WebCookieBridge.FromWebView(Cookies, Store.StoreUrl);
        using var response = await _http.GetAsync($"app/v1/route?url={Uri.EscapeDataString(link.ToString())}", cancellationToken);
        WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return TryParse<RouteDocument>(body) is { Schema: SchemaIds.Route, Action: { } action } ? action
                : throw new ScreenException((int)response.StatusCode, "bad_document", "The store sent an answer this app can't read.");
        }
        if (response.StatusCode == HttpStatusCode.NotFound && TryParse<ErrorDocument>(body)?.Code == "not_found")
            return null;
        throw new ScreenException((int)response.StatusCode, "http_" + (int)response.StatusCode, $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>
    /// POST /app/v1/account/delete: permanently deletes the signed-in customer's account. Throws a
    /// <see cref="ScreenException"/> with the store's message (wrong password, locked out) when it doesn't.
    /// </summary>
    public async Task DeleteAccountAsync(string password, CancellationToken cancellationToken = default)
    {
        WebCookieBridge.FromWebView(Cookies, Store.StoreUrl);
        using var content = new StringContent(JsonSerializer.Serialize(new AccountDeletion(password), Json),
            System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync("app/v1/account/delete", content, cancellationToken);
        if (response.IsSuccessStatusCode)
            return;
        var error = TryParse<ErrorDocument>(await response.Content.ReadAsStringAsync(cancellationToken));
        throw new ScreenException((int)response.StatusCode, error?.Code ?? "http_" + (int)response.StatusCode,
            error?.Message ?? $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>GET /app/v1/auth: the sign-in screen's methods (Google, Facebook…), pages and texts.</summary>
    public async Task<AuthOptions> AuthOptionsAsync(CancellationToken cancellationToken = default)
    {
        WebCookieBridge.FromWebView(Cookies, Store.StoreUrl);
        using var response = await _http.GetAsync("app/v1/auth", cancellationToken);
        WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.IsSuccessStatusCode && TryParse<AuthOptions>(body) is { Schema: SchemaIds.Auth } options)
            return options;
        throw new ScreenException((int)response.StatusCode, "http_" + (int)response.StatusCode,
            response.StatusCode == HttpStatusCode.NotFound
                ? "This store's app plugin is older than the app. Sign in on the website."
                : $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>POST /app/v1/auth/login: signs the shopper in with email (or username) and password.</summary>
    public Task<AuthResult> LoginAsync(string usernameOrEmail, string password, CancellationToken cancellationToken = default) =>
        PostAuthAsync("app/v1/auth/login", new LoginRequest(usernameOrEmail, password), cancellationToken);

    /// <summary>POST /app/v1/auth/exchange: the browser sign-in's one-time code, for a signed-in cookie.</summary>
    public Task<AuthResult> ExchangeAsync(string code, string verifier, CancellationToken cancellationToken = default) =>
        PostAuthAsync("app/v1/auth/exchange", new CodeExchange(code, verifier), cancellationToken);

    private async Task<AuthResult> PostAuthAsync<T>(string path, T body, CancellationToken cancellationToken)
    {
        WebCookieBridge.FromWebView(Cookies, Store.StoreUrl);
        using var content = new StringContent(JsonSerializer.Serialize(body, Json), System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync(path, content, cancellationToken);
        // The signed-in cookie goes to the web view too: cart, checkout and account pages are signed in.
        WebCookieBridge.ToWebView(Cookies, Store.StoreUrl);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.IsSuccessStatusCode && TryParse<AuthResult>(text) is { Schema: SchemaIds.Auth } result)
            return result;
        var error = TryParse<ErrorDocument>(text);
        return new AuthResult(SchemaIds.Auth, false, error?.Code ?? "http_" + (int)response.StatusCode,
            error?.Message ?? $"The store answered {(int)response.StatusCode}.");
    }

    /// <summary>Forgets the shopper on both sides (after the account was deleted): the next call starts a new guest.</summary>
    public void ForgetCustomer()
    {
        foreach (System.Net.Cookie cookie in Cookies.GetCookies(Store.StoreUrl))
            cookie.Expired = true;
        WebCookieBridge.Clear(Store.StoreUrl);
    }

    private static async Task<ScreenDocument?> ReadCacheAsync(string file)
    {
        try
        {
            return File.Exists(file) ? TryParse<ScreenDocument>(await File.ReadAllTextAsync(file)) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static T? TryParse<T>(string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
