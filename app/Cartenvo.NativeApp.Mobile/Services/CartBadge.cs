namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// The Cart tab's badge: the number the website's header shows for the cart, asked from the store
/// (GET /app/v1/cart) at start, after every store page and when a page reports an ajax add to cart
/// (<see cref="AppBridge"/>). The store is the only source, so the badge matches the web cart.
/// </summary>
public static class CartBadge
{
    private static ScreenClient? _client;
    private static Action<int>? _show;
    private static bool _busy;
    private static bool _again;

    /// <summary>The last count the store gave; -1 before the first answer.</summary>
    public static int Count { get; private set; } = -1;

    /// <summary>Set by the tab bar: where the count is drawn.</summary>
    public static void Attach(ScreenClient client, Action<int> show)
    {
        _client = client;
        _show = show;
    }

    /// <summary>Asks the store again. Calls while a request is out are folded into one more request.</summary>
    public static async Task RefreshAsync()
    {
        if (_client == null)
            return;
        if (_busy)
        {
            _again = true;
            return;
        }
        _busy = true;
        try
        {
            do
            {
                _again = false;
                if (await _client.CartCountAsync() is { } count && count != Count)
                {
                    Count = count;
                    MainThread.BeginInvokeOnMainThread(() => _show?.Invoke(count));
                }
            } while (_again);
        }
        finally
        {
            _busy = false;
        }
    }
}
