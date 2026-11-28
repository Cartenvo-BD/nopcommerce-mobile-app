namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// The app's own no-connection screen, shown instead of the web view's error page or an empty screen. Retry runs
/// the given load again.
/// </summary>
public sealed class OfflineView : ContentView
{
    private readonly Label _message = new()
    {
        HorizontalTextAlignment = TextAlignment.Center,
        TextColor = Colors.Gray,
        AutomationId = "offline-message"
    };

    public OfflineView(Func<Task> retry)
    {
        BackgroundColor = Color.FromArgb("#F7F7F7");
        var button = new Button { Text = "Try again", HorizontalOptions = LayoutOptions.Center, AutomationId = "offline-retry" };
        button.Clicked += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                await retry();
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        Content = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Padding = new Thickness(32),
            Spacing = 12,
            Children =
            {
                new Label { Text = "No connection", FontSize = 20, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center },
                _message,
                button
            }
        };
        Show(null);
    }

    /// <param name="message">Null: the usual "check your connection" text.</param>
    public void Show(string? message) =>
        _message.Text = message ?? (Connectivity.Current.NetworkAccess == NetworkAccess.Internet
            ? "Can't reach the store right now."
            : "You're offline. Check your connection.");
}
