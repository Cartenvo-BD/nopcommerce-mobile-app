using System.Text.Json;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// The per-store settings baked into each store's build (Resources/Raw/store.json). The app code is the same for
/// every store; only this file, the icon and the app id change (app/Build-Brand.ps1 writes them from the store's
/// build manifest).
/// </summary>
/// <param name="Color">The store's colour (buttons, the selected tab), or null for the app's default.</param>
/// <param name="Header">The website's header from the build manifest, for the top bar until the first screen loads.</param>
public sealed record StoreConfig(Uri StoreUrl, FirebaseConfig? Firebase, Color? Color = null, Cartenvo.Plugin.Misc.NativeApp.Screens.StoreHeader? Header = null)
{
    /// <summary>Added to the user agent of API calls and of the web view, so the store can tell app traffic apart
    /// and render pages in app mode.</summary>
    public static string UserAgentToken => $"NopApp/{AppInfo.Current.VersionString}";

    public static StoreConfig Load()
    {
        using var stream = FileSystem.OpenAppPackageFileAsync("store.json").GetAwaiter().GetResult();
        var raw = JsonSerializer.Deserialize<RawConfig>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("store.json is empty.");
        if (!Uri.TryCreate(raw.StoreUrl, UriKind.Absolute, out var url))
            throw new InvalidOperationException($"store.json: '{raw.StoreUrl}' is not an absolute URL.");
        var firebase = raw.Firebase is { ProjectId.Length: > 0, ApplicationId.Length: > 0, ApiKey.Length: > 0, SenderId.Length: > 0 }
            ? raw.Firebase
            : null;
        var color = raw.Color is { Length: > 0 } && Microsoft.Maui.Graphics.Color.TryParse(raw.Color, out var parsed) ? parsed : null;
        return new StoreConfig(url, firebase, color, raw.Header);
    }

    /// <summary>True for a page of this store (same scheme, host and port).</summary>
    public bool IsStorePage(Uri url) => Uri.Compare(url, StoreUrl, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    private sealed record RawConfig(string? StoreUrl, FirebaseConfig? Firebase, string? Color, Cartenvo.Plugin.Misc.NativeApp.Screens.StoreHeader? Header);
}

/// <summary>
/// The store's Firebase app (Firebase console → Project settings → Your apps → the Android app): project ID, app ID
/// ("1:…:android:…"), Web API key and project number (sender ID). Without it the app has no push notifications.
/// </summary>
public sealed record FirebaseConfig(string ProjectId, string ApplicationId, string ApiKey, string SenderId);
