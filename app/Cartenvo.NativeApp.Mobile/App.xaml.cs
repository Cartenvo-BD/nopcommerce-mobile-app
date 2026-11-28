using Cartenvo.NativeApp.Mobile.Pages;
using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile;

public partial class App : Application
{
    private readonly ScreenClient _client;
    private readonly ActionRunner _actions;

    public App(ScreenClient client, ActionRunner actions)
    {
        InitializeComponent();
        // The block views paint light card backgrounds, so dark mode would give white text on white cards. Stay
        // light until the screen document carries the store's theme colours.
        UserAppTheme = AppTheme.Light;
        // The store's colour, from its build manifest. Styles take Primary as a dynamic resource, so this wins over
        // Colors.xaml.
        if (client.Store.Color is { } color)
            Resources["Primary"] = color;
        // The top bar looks like the website's header (logo, colours); each screen brings the store's latest.
        AppHeader.Init(Resources, client.Store.Header);
        _client = client;
        _actions = actions;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var tabs = new MainTabs(_client, _actions);
        var window = new Window(tabs);
        // A tapped notification opens its page on top of whatever tab is showing.
        window.Activated += (_, _) =>
        {
            Push.Attach(action => _actions.RunAsync(tabs.CurrentNavigation, action));
            // A store link the app was opened with: its screen or page on top of the tab showing.
            DeepLinks.Attach(link => DeepLinks.OpenAsync(_client, link, action => _actions.RunAsync(tabs.CurrentNavigation, action)));
        };
        window.Deactivated += (_, _) => { Push.Detach(); DeepLinks.Detach(); };
        window.Destroying += (_, _) => { Push.Detach(); DeepLinks.Detach(); };
        return window;
    }
}
