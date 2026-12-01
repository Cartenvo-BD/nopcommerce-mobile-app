using System.Security.Cryptography;
using System.Text;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Signing in with Google, Facebook or another of the store's methods. Google and Facebook refuse to sign in inside
/// an app's web view, so this happens in the phone's browser (a Chrome Custom Tab), like the website does:
/// <list type="number">
///   <item>the app opens the store's /app/v1/auth/external page with the SHA-256 of a secret only it knows;</item>
///   <item>the store's own plugin signs the customer in there, and the store sends the browser to this app's URL
///   scheme (its package name) with a one-time code: <see cref="Callback"/>;</item>
///   <item>the app trades the code and the secret for its own signed-in cookie (POST /app/v1/auth/exchange).</item>
/// </list>
/// </summary>
public static class BrowserSignIn
{
    private static TaskCompletionSource<Uri>? _pending;

    /// <summary>The app's URL scheme: its package name, lower case, '_' (not allowed in schemes) as '-'.</summary>
    public static string Scheme => AppInfo.Current.PackageName.ToLowerInvariant().Replace('_', '-');

    public static bool InProgress => _pending is { Task.IsCompleted: false };

    /// <summary>
    /// Opens the browser at the store's sign-in page for <paramref name="method"/> and waits until the browser comes
    /// back to the app (or <paramref name="cancellationToken"/> fires: the shopper gave up). Returns the one-time
    /// code and the secret to exchange it with; throws <see cref="SignInFailedException"/> when the store says the
    /// sign-in didn't finish.
    /// </summary>
    public static async Task<(string Code, string Verifier)> RunAsync(Uri store, string method, CancellationToken cancellationToken)
    {
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var start = new Uri(store, $"app/v1/auth/external?method={Uri.EscapeDataString(method)}&challenge={challenge}&platform={Push.Platform}");

        var pending = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _pending, pending)?.TrySetCanceled();
        using var registration = cancellationToken.Register(() => pending.TrySetCanceled());
        await Browser.Default.OpenAsync(start, new BrowserLaunchOptions
        {
            LaunchMode = BrowserLaunchMode.SystemPreferred,
            TitleMode = BrowserTitleMode.Show
        });
        var answer = await pending.Task;

        var query = System.Web.HttpUtility.ParseQueryString(answer.Query);
        var code = query["code"];
        if (string.IsNullOrEmpty(code))
            throw new SignInFailedException(query["error"]);
        return (code, verifier);
    }

    /// <summary>The browser came back to the app's URL scheme (Android: SignInCallbackActivity).</summary>
    public static void Callback(Uri uri)
    {
        if (uri.Scheme.Equals(Scheme, StringComparison.OrdinalIgnoreCase))
            _pending?.TrySetResult(uri);
    }

    /// <summary>
    /// A store address that belongs to a sign-in in progress in the browser: Google's or Facebook's return to the
    /// store (/signin-google, …/LoginCallback) or the store's /app/v1/auth pages. Android may hand these to the app
    /// as store links (App Links); they must finish in the browser, which holds the sign-in's cookies.
    /// </summary>
    public static bool IsBrowserStep(Uri link)
    {
        var path = link.AbsolutePath.ToLowerInvariant();
        return path.StartsWith("/signin-", StringComparison.Ordinal) || path.Contains("/app/v1/auth/", StringComparison.Ordinal)
            || path.EndsWith("/logincallback", StringComparison.Ordinal) || path.EndsWith("/logincallback/", StringComparison.Ordinal);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>The store sent the browser back without a sign-in (cancelled at Google, registration needs approval…).</summary>
public sealed class SignInFailedException(string? code) : Exception(code ?? "sign_in_failed")
{
    public string? Code { get; } = code;
}
