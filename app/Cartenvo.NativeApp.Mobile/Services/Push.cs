using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppAction = Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Push notifications, the part shared by Android and iOS:
/// <list type="bullet">
///   <item>the platform sets <see cref="TokenSource"/> once Firebase is ready;</item>
///   <item><see cref="SyncAsync"/> tells the store which customer this phone's token belongs to, whenever the
///   token or the signed-in customer changed (start-up, after every web page, a new token);</item>
///   <item>a tapped notification hands its action to <see cref="Opened"/>, which runs it as soon as the app's
///   navigation is ready (<see cref="Attach"/>).</item>
/// </list>
/// </summary>
public static class Push
{
    private const string RegisteredKey = "push.registered";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { AllowOutOfOrderMetadataProperties = true };
    private static AppAction? _pending;
    private static Func<AppAction, Task>? _runner;

    /// <summary>The platform's current push token, or null when push isn't available.</summary>
    public static Func<Task<string?>>? TokenSource { get; set; }

    public static string Platform => DeviceInfo.Platform == DevicePlatform.iOS ? "ios" : "android";

    public static bool Available => TokenSource != null;

    /// <summary>Asks for the notification permission (Android 13+, iOS) once, then registers the token.</summary>
    public static async Task AskAndSyncAsync(ScreenClient client)
    {
        if (!Available)
            return;
        try
        {
            if (await Permissions.CheckStatusAsync<Permissions.PostNotifications>() != PermissionStatus.Granted)
                await Permissions.RequestAsync<Permissions.PostNotifications>();
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or PermissionException)
        {
            // Older Android: no runtime permission.
        }
        await SyncAsync(client);
    }

    /// <summary>Registers the token for the customer the app is signed in as, unless the store already has that.</summary>
    public static async Task SyncAsync(ScreenClient client, string? token = null)
    {
        if (TokenSource == null)
            return;
        await Gate.WaitAsync();
        try
        {
            token ??= await TokenSource();
            if (string.IsNullOrEmpty(token))
                return;
            var key = RegistrationKey(client, token);
            if (Preferences.Default.Get(RegisteredKey, "") == key)
                return;
            await client.RegisterDeviceAsync(token, Platform);
            Preferences.Default.Set(RegisteredKey, key);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ScreenException)
        {
            // Offline or the store is down: the next start or page load tries again.
            System.Diagnostics.Debug.WriteLine($"Push registration failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            // Firebase not reachable (no Play services, no network on first start).
            System.Diagnostics.Debug.WriteLine($"Push token unavailable: {ex}");
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>A notification was tapped; its "action" data is a nopapp action as JSON.</summary>
    public static void Opened(string? actionJson)
    {
        if (string.IsNullOrWhiteSpace(actionJson))
            return;
        AppAction? action;
        try
        {
            action = JsonSerializer.Deserialize<AppAction>(actionJson, Json);
        }
        catch (JsonException)
        {
            return;
        }
        if (action == null)
            return;
        if (_runner is { } run)
            MainThread.BeginInvokeOnMainThread(async () => await run(action));
        else
            _pending = action;
    }

    /// <summary>The app's navigation is ready: run tapped actions from now on, and the one that started the app.</summary>
    public static void Attach(Func<AppAction, Task> runner)
    {
        _runner = runner;
        if (Interlocked.Exchange(ref _pending, null) is { } pending)
            MainThread.BeginInvokeOnMainThread(async () => await runner(pending));
    }

    /// <summary>
    /// The window stopped being the active one (app in the background, or Back destroyed the activity): hold tapped
    /// actions until a window attaches again. Running one on a destroyed window's navigation crashes Android.
    /// </summary>
    public static void Detach() => _runner = null;

    /// <summary>Token + store + customer cookies: changes when any of them does, so sign-in and sign-out re-register.</summary>
    private static string RegistrationKey(ScreenClient client, string token)
    {
        var cookies = client.Cookies.GetCookies(client.Store.StoreUrl);
        var identity = $"{token}|{client.Store.StoreUrl}|{cookies[".Nop.Authentication"]?.Value}|{cookies[".Nop.Customer"]?.Value}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
    }
}
