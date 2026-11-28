using System.Net.Security;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Debug builds only: accept the ASP.NET development certificate of a store on localhost (the PC's store reached
/// through <c>adb reverse</c>). Release builds accept only certificates the device trusts.
/// </summary>
public static class DevCertificates
{
    public static bool IsDevStore(Uri? url) =>
#if DEBUG
        url is { IsLoopback: true, Scheme: "https" };
#else
        false;
#endif

    public static bool Validate(HttpRequestMessage request, SslPolicyErrors errors) =>
        errors == SslPolicyErrors.None || IsDevStore(request.RequestUri);

    private static readonly Lazy<HttpClient> ImageHttp = new(() => new HttpClient(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = (request, _, _, errors) => Validate(request, errors)
    }));

    /// <summary>
    /// A picture from the store. The platform image loader trusts only device certificates, so a dev store's
    /// pictures are downloaded with this class's client instead (not cached; dev only).
    /// </summary>
    public static ImageSource Image(Uri url) => IsDevStore(url)
        ? ImageSource.FromStream(ct => ImageHttp.Value.GetStreamAsync(url, ct))
        : new UriImageSource { Uri = url, CacheValidity = TimeSpan.FromDays(7) };
}

#if ANDROID
/// <summary>
/// The MAUI web view client, plus <see cref="DevCertificates"/> for the dev store's certificate and the store pages'
/// nopapp:// messages (<see cref="AppBridge"/>), which never become a navigation.
/// </summary>
public sealed class AppModeWebViewClient(Microsoft.Maui.Handlers.WebViewHandler handler) : Microsoft.Maui.Platform.MauiWebViewClient(handler)
{
    public override bool ShouldOverrideUrlLoading(Android.Webkit.WebView? view, Android.Webkit.IWebResourceRequest? request)
    {
        var url = request?.Url?.ToString();
        if (AppBridge.IsMessage(url))
        {
            AppBridge.Receive(url!);
            return true;
        }
        return base.ShouldOverrideUrlLoading(view, request);
    }

    /// <summary>A page (not a picture or script in it) could not load: no connection, store down, DNS.</summary>
    public static event Action<Android.Webkit.WebView>? PageFailed;

    public override void OnReceivedError(Android.Webkit.WebView? view, Android.Webkit.IWebResourceRequest? request, Android.Webkit.WebResourceError? error)
    {
        base.OnReceivedError(view, request, error);
        if (view != null && request?.IsForMainFrame == true)
            PageFailed?.Invoke(view);
    }

    public override void OnReceivedSslError(Android.Webkit.WebView? view, Android.Webkit.SslErrorHandler? sslHandler, Android.Net.Http.SslError? error)
    {
        if (Uri.TryCreate(error?.Url, UriKind.Absolute, out var url) && DevCertificates.IsDevStore(url))
            sslHandler?.Proceed();
        else
            base.OnReceivedSslError(view, sslHandler, error);
    }
}
#endif
