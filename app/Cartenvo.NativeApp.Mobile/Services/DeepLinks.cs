using AppAction = Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction;
using OpenWebAction = Cartenvo.Plugin.Misc.NativeApp.Screens.OpenWebAction;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Store links the app was opened with (Android App Links, iOS Universal Links): an email's product link, a shared
/// category. The store says what each link is (GET /app/v1/route): a native screen, a page for the web view, or a
/// link that stays in the browser. Held until the app's navigation is ready, like a tapped notification.
/// </summary>
public static class DeepLinks
{
    private static Uri? _pending;
    private static Func<Uri, Task>? _runner;

    public static void Opened(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var link) || link.Scheme is not ("http" or "https"))
            return;
        // Google or Facebook sending the browser back to the store, handed to the app as a store link: the sign-in
        // finishes in the browser, which holds its cookies.
        if (BrowserSignIn.InProgress && BrowserSignIn.IsBrowserStep(link))
        {
            MainThread.BeginInvokeOnMainThread(async () => await Browser.Default.OpenAsync(link, BrowserLaunchMode.SystemPreferred));
            return;
        }
        if (_runner is { } run)
            MainThread.BeginInvokeOnMainThread(async () => await run(link));
        else
            _pending = link;
    }

    public static void Attach(Func<Uri, Task> runner)
    {
        _runner = runner;
        if (Interlocked.Exchange(ref _pending, null) is { } pending)
            MainThread.BeginInvokeOnMainThread(async () => await runner(pending));
    }

    public static void Detach() => _runner = null;

    /// <summary>
    /// Runs the store's answer for the link. Offline or with a store that can't answer, a store page still opens in
    /// the web view (which shows the no-connection screen); a link the store leaves to the browser opens there.
    /// </summary>
    public static async Task OpenAsync(ScreenClient client, Uri link, Func<AppAction, Task> run)
    {
        AppAction? action;
        try
        {
            action = await client.RouteAsync(link);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ScreenException)
        {
            action = new OpenWebAction(link.ToString());
        }
        if (action != null)
            await run(action);
        else
            await Browser.Default.OpenAsync(link, BrowserLaunchMode.SystemPreferred);
    }
}
