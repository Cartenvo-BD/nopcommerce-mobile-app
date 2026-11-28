namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Messages from store pages to the app. In app mode the plugin's page script navigates to a nopapp:// address, which
/// the web view intercepts (the page stays where it is):
/// <list type="bullet">
///   <item><c>nopapp://cart?added=1</c>: an ajax add to cart succeeded; haptic tick and a new cart badge.</item>
/// </list>
/// Unknown messages are ignored, so the plugin can add some before the app knows them.
/// </summary>
public static class AppBridge
{
    public const string Scheme = "nopapp";

    public static bool IsMessage(string? url) =>
        url != null && url.StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase);

    public static void Receive(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var message))
            return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            switch (message.Host.ToLowerInvariant())
            {
                case "cart":
                    if (message.Query.Contains("added=1", StringComparison.Ordinal))
                    {
                        try
                        {
                            HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                        }
                        catch (FeatureNotSupportedException)
                        {
                            // No vibration motor.
                        }
                    }
                    await CartBadge.RefreshAsync();
                    break;
            }
        });
    }
}
