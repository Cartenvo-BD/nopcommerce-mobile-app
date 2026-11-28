using System.Net;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Keeps one shopper across native screens and web pages. The web view's cookie store is the jar that survives app
/// restarts; the HttpClient's <see cref="CookieContainer"/> is an in-memory mirror of it:
/// <list type="bullet">
///   <item>at start-up and after every web page, cookies are copied web view → app (<see cref="FromWebView"/>), so
///   a sign-in, sign-out or new cart in a web page is seen by the next API call;</item>
///   <item>after every API call, cookies are copied app → web view (<see cref="ToWebView"/>), so a guest customer
///   created by the API is the one that adds to cart on the product page.</item>
/// </list>
/// </summary>
public static class WebCookieBridge
{
    public static void ToWebView(CookieContainer jar, Uri store)
    {
#if ANDROID
        var manager = Android.Webkit.CookieManager.Instance!;
        manager.SetAcceptCookie(true);
        var origin = store.GetLeftPart(UriPartial.Authority);
        foreach (Cookie cookie in jar.GetCookies(store))
        {
            var value = $"{cookie.Name}={cookie.Value}; path={(string.IsNullOrEmpty(cookie.Path) ? "/" : cookie.Path)}";
            if (cookie.Expires != DateTime.MinValue)
                value += $"; expires={cookie.Expires.ToUniversalTime():R}";
            if (cookie.HttpOnly)
                value += "; HttpOnly";
            if (cookie.Secure)
                value += "; Secure";
            manager.SetCookie(origin, value);
        }
        manager.Flush();
#endif
    }

    public static void FromWebView(CookieContainer jar, Uri store)
    {
        var web = WebCookies(store);
        var app = jar.GetCookies(store);
        // SetCookies (not Add) so the cookie lands under the same key as the server's own host-only Set-Cookie
        // and replaces it instead of being sent twice.
        foreach (Cookie cookie in app)
        {
            // A cookie the web page removed (sign-out) goes from the app too.
            if (!web.ContainsKey(cookie.Name))
                jar.SetCookies(store, $"{cookie.Name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/");
        }
        foreach (var (name, value) in web)
        {
            var existing = app[name];
            if (existing == null || existing.Value != value)
                jar.SetCookies(store, $"{name}={value}; path=/" + (existing?.HttpOnly == true ? "; httponly" : ""));
        }
    }

    /// <summary>Removes the store's cookies from the web view (the app shows no other site's pages).</summary>
    public static void Clear(Uri store)
    {
#if ANDROID
        var manager = Android.Webkit.CookieManager.Instance!;
        var origin = store.GetLeftPart(UriPartial.Authority);
        foreach (var name in WebCookies(store).Keys)
            manager.SetCookie(origin, $"{name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/");
        manager.Flush();
#endif
    }

    /// <summary>The cookies the web view would send to the store (HttpOnly ones included).</summary>
    public static Dictionary<string, string> WebCookies(Uri store)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
#if ANDROID
        var header = Android.Webkit.CookieManager.Instance!.GetCookie(store.GetLeftPart(UriPartial.Authority));
        foreach (var part in (header ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var eq = part.IndexOf('=');
            if (eq > 0)
                result[part[..eq]] = part[(eq + 1)..];
        }
#endif
        return result;
    }
}
