using Cartenvo.NativeApp.Mobile.Pages;
using Cartenvo.Plugin.Misc.NativeApp.Screens;
using AppAction = Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>Does what a tapped item's action says.</summary>
public sealed class ActionRunner(ScreenClient client)
{
    /// <summary>The screens this app version draws natively. Any other open_screen uses its fallback URL.</summary>
    private static readonly HashSet<string> NativeScreens = new(StringComparer.OrdinalIgnoreCase) { "home", "categories", "more", "category", "manufacturer", "notifications" };

    /// <summary>Set by the tab bar: shows the tab for a screen name, false when no tab has it.</summary>
    public Func<string, bool>? ShowTab { get; set; }

    public Task RunAsync(INavigation navigation, AppAction? action)
    {
        switch (action)
        {
            case OpenScreenAction { Screen: "delete_account" }:
                return navigation.PushAsync(new DeleteAccountPage(client, null));
            case OpenScreenAction { Screen: "search", Query.Length: > 0 } open:
                // Search results for a link like /search?q=shoes; without words it is the Search tab.
                var words = System.Web.HttpUtility.ParseQueryString(open.Query)["q"];
                return navigation.PushAsync(new ScreenPage("search", client, this, open.Query, words));
            case OpenScreenAction { Screen: var screen } when ShowTab?.Invoke(screen) == true:
                return Task.CompletedTask;
            case OpenScreenAction open when NativeScreens.Contains(open.Screen):
                return navigation.PushAsync(new ScreenPage(open.Screen, client, this, open.Id > 0 ? $"id={open.Id}" : null));
            case OpenScreenAction open:
                return OpenWebAsync(navigation, open.FallbackUrl);
            case OpenWebAction open:
                return OpenWebAsync(navigation, open.Url);
            default:
                return Task.CompletedTask;
        }
    }

    private Task OpenWebAsync(INavigation navigation, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return Task.CompletedTask;
        // A phone number, an e-mail address: the phone's dialer or mail app.
        if (uri.Scheme is not ("http" or "https"))
            return Launcher.Default.TryOpenAsync(uri);
        // The website's login page: the app's own sign-in screen.
        if (Pages.LoginPage.IsLoginPage(client.Store, uri))
            return navigation.PushAsync(new LoginPage(client));
        // Store pages open in the app-mode web view; links to anywhere else (a banner to a blog, a social page)
        // open in the system browser.
        return client.Store.IsStorePage(uri)
            ? navigation.PushAsync(new WebPage(uri, client))
            : Browser.Default.OpenAsync(uri, BrowserLaunchMode.SystemPreferred);
    }
}
