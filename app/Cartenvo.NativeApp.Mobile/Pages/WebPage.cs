using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// A store page (product, cart, checkout) in the app-mode web view. It shares the customer cookie with the native
/// screens, so the cart, sign-in and currency are the same on both sides.
/// </summary>
public sealed class WebPage : ContentPage
{
    private readonly ScreenClient _client;
    private readonly WebView _web;
    private readonly Uri _start;
    private readonly OfflineView _offline;
    private readonly bool _reloadOnReturn;
    private string? _current;
    private bool _shown;
    private ToolbarItem? _shareItem;

    /// <param name="reloadOnReturn">
    /// Reload the start page each time the page comes back on screen (the cart tab: the cart changes on other
    /// pages). Pages navigated to from there are left as they are, so a half-filled checkout is never reloaded.
    /// </param>
    public WebPage(Uri url, ScreenClient client, bool reloadOnReturn = false)
    {
        _client = client;
        _start = url;
        _reloadOnReturn = reloadOnReturn;
        WebCookieBridge.ToWebView(client.Cookies, client.Store.StoreUrl);

        _web = new WebView { Source = new UrlWebViewSource { Url = url.ToString() } };
        _web.Navigating += (_, e) =>
        {
            // Android handles these in AppModeWebViewClient; other platforms see them here.
            if (AppBridge.IsMessage(e.Url))
            {
                e.Cancel = true;
                AppBridge.Receive(e.Url);
            }
        };
        _web.Navigated += OnNavigated;
        // No connection: the app's own screen over the web view's error page.
        _offline = new OfflineView(() =>
        {
            _offline!.IsVisible = false;
            _web.Reload();
            return Task.CompletedTask;
        }) { IsVisible = false };
        Content = new Grid { Children = { _web, _offline } };
#if ANDROID
        Loaded += (_, _) => Services.AppModeWebViewClient.PageFailed += OnPageFailed;
        Unloaded += (_, _) => Services.AppModeWebViewClient.PageFailed -= OnPageFailed;
#endif
    }

#if ANDROID
    private void OnPageFailed(Android.Webkit.WebView view)
    {
        if (ReferenceEquals(view, _web.Handler?.PlatformView))
            MainThread.BeginInvokeOnMainThread(ShowOffline);
    }
#endif

    private void ShowOffline()
    {
        _offline.Show(null);
        _offline.IsVisible = true;
    }

    private async void OnNavigated(object? sender, WebNavigatedEventArgs e)
    {
        WebCookieBridge.FromWebView(_client.Cookies, _client.Store.StoreUrl);
        _current = e.Url;
        if (e.Result is WebNavigationResult.Failure or WebNavigationResult.Timeout)
            ShowOffline();
        if (e.Result != WebNavigationResult.Success || _offline.IsVisible)
            return;
        // The order is placed: now the shopper has a reason to allow notifications (order updates). Otherwise a
        // sign-in or sign-out on this page moves the phone's notifications to that customer.
        if (IsOrderCompleted(e.Url))
            _ = Push.AskAndSyncAsync(_client);
        else
            _ = Push.SyncAsync(_client);
        // The cart page, a product page's form post, a sign-in (a guest cart merges into the account's).
        _ = CartBadge.RefreshAsync();
        try
        {
            // The page's own heading ("Shopping cart", the product name): document.title carries the store name and
            // SEO suffixes that crowd the app bar.
            var title = await _web.EvaluateJavaScriptAsync(
                "(function(){var h=document.querySelector('#main h1, main h1, h1');" +
                "return ((h&&h.innerText)||document.title||'').replace(/\\s+/g,' ').trim();})()");
            Title = title?.Trim('"').Trim() ?? "";
            // A product page carries the address to share (the plugin's nopapp-share meta tag).
            var share = await _web.EvaluateJavaScriptAsync(
                "(function(){var m=document.querySelector('meta[name=\"nopapp-share\"]');return m?m.content:'';})()");
            UpdateShareItem(share?.Trim('"').Replace(@"\/", "/").Trim());
        }
        catch (Exception)
        {
            // The title and the Share button are extras; the page itself works.
            UpdateShareItem(null);
        }
    }

    /// <summary>The Share button in the top bar: the system share sheet with the product's name and address.</summary>
    private void UpdateShareItem(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            if (_shareItem != null)
                ToolbarItems.Remove(_shareItem);
            _shareItem = null;
            return;
        }
        if (_shareItem == null)
        {
            _shareItem = new ToolbarItem { Text = "Share", IconImageSource = "icon_share.png", AutomationId = "share" };
            ToolbarItems.Add(_shareItem);
        }
        _shareItem.Command = new Command(async () =>
        {
            try
            {
                await Share.Default.RequestAsync(new ShareTextRequest { Title = Title, Subject = Title, Text = Title, Uri = uri.ToString() });
            }
            catch (FeatureNotSupportedException)
            {
                // No share sheet on this device.
            }
        });
    }

    /// <summary>nopCommerce's "Your order has been successfully processed" page: /checkout/completed/{orderId}.</summary>
    private bool IsOrderCompleted(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && _client.Store.IsStorePage(uri)
        && uri.AbsolutePath.TrimEnd('/').Contains("/checkout/completed", StringComparison.OrdinalIgnoreCase);

    protected override bool OnBackButtonPressed()
    {
        if (_web.CanGoBack)
        {
            _web.GoBack();
            return true;
        }
        return base.OnBackButtonPressed();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_shown && _reloadOnReturn && Uri.TryCreate(_current, UriKind.Absolute, out var current)
            && current.AbsolutePath.TrimEnd('/') == _start.AbsolutePath.TrimEnd('/'))
        {
            WebCookieBridge.ToWebView(_client.Cookies, _client.Store.StoreUrl);
            _web.Reload();
        }
        _shown = true;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        WebCookieBridge.FromWebView(_client.Cookies, _client.Store.StoreUrl);
    }
}
