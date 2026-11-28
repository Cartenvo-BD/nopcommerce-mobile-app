using Cartenvo.NativeApp.Mobile.Services;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// The app's frame: Home, Categories, Search, Cart and More tabs, each with its own back stack. It replaces the
/// website's header, menu and footer, which store pages hide in the app.
/// </summary>
public sealed class MainTabs : Microsoft.Maui.Controls.TabbedPage
{
    private readonly Dictionary<string, NavigationPage> _tabs = new(StringComparer.OrdinalIgnoreCase);
    private readonly ScreenClient _client;
    private readonly ActionRunner _actions;
    // The tab on screen; the Search tab opens search over it instead of becoming it.
    private NavigationPage? _shown;

    public MainTabs(ScreenClient client, ActionRunner actions)
    {
        _client = client;
        _actions = actions;
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().SetToolbarPlacement(ToolbarPlacement.Bottom);
        // The store's colour (App sets Primary from store.json).
        SetDynamicResource(SelectedTabColorProperty, "Primary");

        Add("home", "Home", "tab_home.png", new ScreenPage("home", client, actions));
        Add("categories", "Categories", "tab_categories.png", new ScreenPage("categories", client, actions));
        // A placeholder: tapping the tab opens the search as a modal over the tab on screen (OnTabChanged).
        Add("search", "Search", "tab_search.png", new ContentPage { BackgroundColor = Color.FromArgb("#F7F7F7") });
        Add("cart", "Cart", "tab_cart.png", new WebPage(new Uri(client.Store.StoreUrl, "cart"), client, reloadOnReturn: true));
        Add("more", "More", "tab_more.png", new ScreenPage("more", client, actions));

        // Links to a tab's screen (the home page in a menu) switch to that tab instead of stacking a copy.
        actions.ShowTab = ShowTab;
        CartBadge.Attach(client, ShowCartCount);
        _shown = _tabs["home"];
        CurrentPageChanged += OnTabChanged;
        AppHeader.GoHome = () => ShowTab("home");
    }

    private void OnTabChanged(object? sender, EventArgs e)
    {
        if (CurrentPage == _tabs["search"])
        {
            // Back to the tab the shopper was on, with the search on top of it.
            var back = _shown ?? _tabs["home"];
            Dispatcher.Dispatch(() => CurrentPage = back);
            _ = OpenSearchAsync();
            return;
        }
        _shown = CurrentPage as NavigationPage;
    }

    /// <summary>The search over the tab on screen; what it opens (results, a product) goes on that tab.</summary>
    public async Task OpenSearchAsync()
    {
        if (Navigation.ModalStack.Any(p => p is NavigationPage { RootPage: SearchPage }))
            return;
        var target = (_shown ?? _tabs["home"]).Navigation;
        var modal = new NavigationPage(new SearchPage(_client, _actions, target));
        AppHeader.Style(modal);
        await Navigation.PushModalAsync(modal);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Once the bars are laid out.
        Dispatcher.Dispatch(() => AppHeader.ShowStatusBar());
        if (CartBadge.Count < 0)
            _ = CartBadge.RefreshAsync();
        else
            ShowCartCount(CartBadge.Count);
    }

    /// <summary>The Cart tab's badge. Before the tab bar is on screen, OnAppearing draws it.</summary>
    private void ShowCartCount(int count)
    {
#if ANDROID
        Platforms.Android.TabBadge.Set(Children.IndexOf(_tabs["cart"]), count);
#else
        // MAUI has no badge API; iOS gets UITabBarItem.BadgeValue in the iOS pass. Until then the title says it.
        _tabs["cart"].Title = count > 0 ? $"Cart ({count})" : "Cart";
#endif
    }

    /// <summary>The back stack of the tab on screen: where a tapped notification opens its page.</summary>
    public INavigation CurrentNavigation => (_shown ?? _tabs["home"]).Navigation;

    private void Add(string key, string title, string icon, Page root)
    {
        var tab = new NavigationPage(root) { Title = title, IconImageSource = icon };
        AppHeader.Style(tab);
        _tabs[key] = tab;
        Children.Add(tab);
    }

    private bool ShowTab(string screen)
    {
        if (screen.Equals("search", StringComparison.OrdinalIgnoreCase))
        {
            _ = OpenSearchAsync();
            return true;
        }
        if (!_tabs.TryGetValue(screen, out var tab))
            return false;
        CurrentPage = tab;
        _ = tab.PopToRootAsync(false);
        return true;
    }
}
