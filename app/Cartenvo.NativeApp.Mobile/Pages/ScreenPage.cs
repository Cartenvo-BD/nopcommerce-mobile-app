using System.Collections.ObjectModel;
using Cartenvo.Plugin.Misc.NativeApp.Screens;
using Cartenvo.NativeApp.Mobile.Services;

namespace Cartenvo.NativeApp.Mobile.Pages;

/// <summary>
/// Any server-driven screen: downloads its document and draws the blocks in order. Pull down to reload. A screen
/// with a product grid (category, search results) scrolls as one list: the other blocks on top, then the products
/// two per row, with the next page loaded as the end comes near.
/// </summary>
public sealed class ScreenPage : ContentPage
{
    private readonly string _screen;
    private readonly string? _query;
    // The heading the opener gave (the search words) when the document has none.
    private readonly string? _heading;
    private readonly ScreenClient _client;
    private readonly ActionRunner _actions;
    private readonly VerticalStackLayout _blocks = new() { Spacing = 24, Padding = new Thickness(16) };
    private readonly Label _status = new() { FontSize = 11, TextColor = Colors.Gray, Margin = new Thickness(16, 0, 16, 16), AutomationId = "spike-status" };
    private readonly RefreshView _refresh;
    private readonly ScrollView _scroll;
    private bool _loaded;
    private string _customerAtLoad = "";

    // The product grid, when the screen has one.
    private CollectionView? _list;
    private readonly ObservableCollection<ProductCard> _products = [];
    private readonly Label _gridMessage = new() { HorizontalTextAlignment = TextAlignment.Center, TextColor = Colors.Gray, Margin = new Thickness(16, 24), IsVisible = false };
    private readonly ActivityIndicator _more = new() { IsRunning = true, IsVisible = false, Margin = new Thickness(0, 16) };
    private ProductGridBlock? _grid;
    private string? _nextCursor;
    private int? _orderBy;
    private bool _loadingMore;
    private ToolbarItem? _sortItem;
    private ToolbarItem? _filterItem;
    // The chosen filter values per query parameter ("specs", "ms"), sent with every request for this screen.
    private Dictionary<string, HashSet<int>> _filters = [];

    private static readonly Dictionary<string, string> Titles = new() { ["home"] = "Shop", ["categories"] = "Categories", ["more"] = "More", ["notifications"] = "Notifications" };

    /// <param name="query">The screen's parameters, escaped: "id=5" for a category, "q=…" for search.</param>
    public ScreenPage(string screen, ScreenClient client, ActionRunner actions, string? query = null, string? title = null)
    {
        _screen = screen;
        _heading = title;
        _query = query;
        _client = client;
        _actions = actions;
        Title = title ?? Titles.GetValueOrDefault(screen, "");
        // Spike diagnostics only on the home screen, and only in Debug builds: they show the customer cookie.
#if DEBUG
        _status.IsVisible = screen == "home";
#else
        _status.IsVisible = false;
#endif
        BackgroundColor = Color.FromArgb("#F7F7F7");

        _scroll = new ScrollView { Content = new VerticalStackLayout { Children = { _blocks, _status } } };
        _refresh = new RefreshView
        {
            Command = new Command(async () => await LoadAsync(force: true)),
            Content = _scroll
        };
        Content = _refresh;

        if (screen == "home")
        {
            // The website's header: the store's logo (every page), then scan and the wishlist (the cart is a tab).
            ToolbarItems.Add(new ToolbarItem
            {
                Text = "Wishlist",
                IconImageSource = "icon_wishlist.png",
                AutomationId = "wishlist",
                Command = new Command(async () => await _actions.RunAsync(Navigation, new OpenWebAction(new Uri(_client.Store.StoreUrl, "wishlist").ToString())))
            });
            ToolbarItems.Add(new ToolbarItem
            {
                Text = "Scan",
                IconImageSource = "icon_scan.png",
                AutomationId = "scan",
                Command = new Command(async () => await Navigation.PushAsync(new ScanPage(_client, _actions)))
            });
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded)
        {
            _loaded = true;
            await LoadAsync(force: false);
            // The notification permission is asked here (the shopper came for notifications) or after an order
            // (WebPage), never at launch. At launch the token is only registered, for phones that already allow it.
            if (_screen == "notifications")
                await Push.AskAndSyncAsync(_client);
            else if (_screen == "home")
                await Push.SyncAsync(_client);
        }
        else if (CustomerStamp() != _customerAtLoad || _screen == "notifications")
        {
            // Signed in or out on a store page: menus and prices may differ for the new customer. The inbox may
            // have a new message since it was last shown.
            await LoadAsync(force: true);
        }
        else
        {
            ShowStatus(null);
        }
    }

    private string? Query(string? cursor = null)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(_query))
            parts.Add(_query);
        if (_orderBy is { } orderBy)
            parts.Add($"orderby={orderBy}");
        foreach (var (param, values) in _filters.Where(f => f.Value.Count > 0).OrderBy(f => f.Key, StringComparer.Ordinal))
            parts.Add($"{Uri.EscapeDataString(param)}={string.Join(',', values.Order())}");
        if (cursor != null)
            parts.Add("cursor=" + Uri.EscapeDataString(cursor));
        return parts.Count == 0 ? null : string.Join("&", parts);
    }

    // Search results change with every product edit and are rarely asked for twice; the inbox is one customer's and
    // changes with every order update. Other screens are kept for offline start.
    private bool Cacheable => _screen is not ("search" or "notifications");

    private async Task LoadAsync(bool force)
    {
        try
        {
            _customerAtLoad = CustomerStamp();
            var result = await _client.GetAsync(_screen, force, query: Query(), cache: Cacheable);
            var document = result.Document;
            AppHeader.Apply(document.Header);
            if (!string.IsNullOrWhiteSpace(document.Title))
                Title = document.Title;

            _blocks.Clear();
            _grid = null;
            // The bar shows the store's logo: the screen's name (the category, the search words) heads the page.
            if ((string.IsNullOrWhiteSpace(document.Title) ? _heading : document.Title) is { Length: > 0 } heading)
                _blocks.Add(AppHeader.Heading(heading));
            foreach (var block in document.Blocks)
            {
                if (block is ProductGridBlock grid)
                {
                    // One grid per screen: it is the scrolling list; anything after it is not drawn.
                    _grid = grid;
                    break;
                }
                if (BlockViews.Create(block, Run, row => Navigation.PushAsync(new LinkListPage(row, _actions)), _client.Store.StoreUrl, email => _client.SubscribeAsync(email)) is { } view)
                    _blocks.Add(view);
            }

            if (_grid != null)
                ShowGrid(_grid);
            else
                ShowBlocks();
            ShowStatus(result.Source);
        }
        catch (ScreenException ex)
        {
            ShowMessage(ex.Message);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // No saved copy to show (ScreenClient falls back to one when it has it): the no-connection screen.
            _blocks.Clear();
            _blocks.Add(new OfflineView(() => LoadAsync(force: true)) { MinimumHeightRequest = 420 });
            ShowBlocks();
            ShowStatus(null);
        }
        finally
        {
            _refresh.IsRefreshing = false;
        }
    }

    private Task Run(Cartenvo.Plugin.Misc.NativeApp.Screens.AppAction? action) => _actions.RunAsync(Navigation, action);

    private void ShowBlocks()
    {
        Detach(_blocks);
        Detach(_status);
        _blocks.Padding = new Thickness(16);
        _scroll.Content = new VerticalStackLayout { Children = { _blocks, _status } };
        _refresh.Content = _scroll;
        UpdateSortItem(null);
    }

    /// <summary>The same block views move between the plain page and the grid's header; a view has one parent.</summary>
    private static void Detach(View view) => (view.Parent as Layout)?.Remove(view);

    private void ShowGrid(ProductGridBlock grid)
    {
        _products.Clear();
        foreach (var product in grid.Items)
            _products.Add(product);
        _nextCursor = grid.NextCursor;
        _gridMessage.Text = grid.Message;
        _gridMessage.IsVisible = !string.IsNullOrWhiteSpace(grid.Message);
        _more.IsVisible = false;

        var reload = _list != null;
        if (_list == null)
        {
            _list = new CollectionView
            {
                ItemsSource = _products,
                ItemsLayout = new GridItemsLayout(2, ItemsLayoutOrientation.Vertical),
                RemainingItemsThreshold = 4,
                Margin = new Thickness(10, 0),
                ItemTemplate = new DataTemplate(ProductCell),
                Footer = new VerticalStackLayout { Children = { _more } }
            };
            _list.RemainingItemsThresholdReached += async (_, _) => await LoadMoreAsync();
        }
        // The blocks above the grid, and the store's message (no results, words too short) under them.
        Detach(_blocks);
        Detach(_gridMessage);
        _blocks.Padding = new Thickness(6, 16, 6, 8);
        _list.Header = new VerticalStackLayout { Children = { _blocks, _gridMessage } };
        _refresh.Content = _list;
        // A new sort or filter starts at the top, heading included (ScrollTo(0) would put the first product there).
        if (reload)
        {
            _list.ItemsSource = null;
            _list.ItemsSource = _products;
        }
        UpdateSortItem(grid);
    }

    private View ProductCell()
    {
        var cell = new ContentView { Padding = new Thickness(6) };
        cell.BindingContextChanged += (_, _) =>
        {
            if (cell.BindingContext is ProductCard product)
                cell.Content = BlockViews.ProductCardView(product, width: null);
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Run((cell.BindingContext as ProductCard)?.Action);
        cell.GestureRecognizers.Add(tap);
        return cell;
    }

    private async Task LoadMoreAsync()
    {
        if (_loadingMore || _nextCursor == null)
            return;
        _loadingMore = true;
        _more.IsVisible = true;
        var cursor = _nextCursor;
        try
        {
            var result = await _client.GetAsync(_screen, force: true, query: Query(cursor), cache: false);
            if (result.Document.Blocks.OfType<ProductGridBlock>().FirstOrDefault() is { } page && cursor == _nextCursor)
            {
                // A product can move between pages when the catalog changes while scrolling; show it once.
                var shown = _products.Select(p => p.Id).ToHashSet();
                foreach (var product in page.Items.Where(p => shown.Add(p.Id)))
                    _products.Add(product);
                _nextCursor = page.NextCursor;
            }
        }
        catch (Exception ex) when (ex is ScreenException or HttpRequestException or TaskCanceledException)
        {
            // Scrolling to the end again retries.
        }
        finally
        {
            _more.IsVisible = false;
            _loadingMore = false;
        }
    }

    /// <summary>The Filter button, with the number of chosen values; only when the grid has filters.</summary>
    private void UpdateFilterItem(ProductGridBlock? grid)
    {
        if (grid?.Filters is not { Count: > 0 } groups)
        {
            if (_filterItem != null)
                ToolbarItems.Remove(_filterItem);
            _filterItem = null;
            return;
        }
        if (_filterItem == null)
        {
            _filterItem = new ToolbarItem { AutomationId = "filter" };
            ToolbarItems.Add(_filterItem);
        }
        var label = string.IsNullOrWhiteSpace(grid.FilterLabel) ? "Filter" : grid.FilterLabel;
        var count = _filters.Values.Sum(v => v.Count);
        _filterItem.Text = count > 0 ? $"{label} ({count})" : label;
        // An icon, with a dot while filters are on; the text is its accessible name.
        _filterItem.IconImageSource = count > 0 ? "icon_filter_on.png" : "icon_filter.png";
        _filterItem.Command = new Command(async () =>
        {
            var chosen = await FilterPage.ShowAsync(Navigation, label, groups, _filters);
            if (chosen == null || SameFilters(chosen, _filters))
                return;
            _filters = chosen;
            _refresh.IsRefreshing = true;
            await LoadAsync(force: true);
        });
    }

    private static bool SameFilters(Dictionary<string, HashSet<int>> a, Dictionary<string, HashSet<int>> b) =>
        a.Where(x => x.Value.Count > 0).All(x => b.TryGetValue(x.Key, out var v) && v.SetEquals(x.Value))
        && b.Where(x => x.Value.Count > 0).All(x => a.TryGetValue(x.Key, out var v) && v.SetEquals(x.Value));

    private void UpdateSortItem(ProductGridBlock? grid)
    {
        UpdateFilterItem(grid);
        if (grid?.SortOptions is not { Count: > 1 } options)
        {
            if (_sortItem != null)
                ToolbarItems.Remove(_sortItem);
            _sortItem = null;
            return;
        }
        if (_sortItem == null)
        {
            _sortItem = new ToolbarItem { AutomationId = "sort", IconImageSource = "icon_sort.png" };
            ToolbarItems.Add(_sortItem);
        }
        _sortItem.Text = string.IsNullOrWhiteSpace(grid.SortLabel) ? "Sort" : grid.SortLabel;
        _sortItem.Command = new Command(async () =>
        {
            var labels = options.Select(o => o.Selected ? "✓ " + o.Label : o.Label).ToArray();
            var picked = await DisplayActionSheetAsync(_sortItem.Text, "Cancel", null, labels);
            var index = Array.IndexOf(labels, picked);
            if (index < 0 || options[index].Selected)
                return;
            _orderBy = options[index].Value;
            _refresh.IsRefreshing = true;
            await LoadAsync(force: true);
        });
    }

    private void ShowMessage(string message)
    {
        _blocks.Clear();
        _blocks.Add(new Label { Text = message, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 80, 0, 0) });
        ShowBlocks();
        ShowStatus(null);
    }

    private string CustomerStamp()
    {
        var cookies = _client.Cookies.GetCookies(_client.Store.StoreUrl);
        return $"{cookies[".Nop.Customer"]?.Value}|{cookies[".Nop.Authentication"]?.Value}";
    }

    private ScreenSource? _lastSource;

    /// <summary>
    /// Spike diagnostics: where the screen came from, and whether the app and the web view hold the same
    /// customer cookie (the thing the spike has to prove).
    /// </summary>
    private void ShowStatus(ScreenSource? source)
    {
        _lastSource = source ?? _lastSource;
        var store = _client.Store.StoreUrl;
        var app = _client.Cookies.GetCookies(store)[".Nop.Customer"]?.Value ?? "none";
        WebCookieBridge.WebCookies(store).TryGetValue(".Nop.Customer", out var web);
        var same = web != null && web == app ? "same customer" : "DIFFERENT customer";
        _status.Text = $"source: {_lastSource?.ToString() ?? "-"}\napp cookie: {app}\nweb cookie: {web ?? "none"}\n{same}";
    }
}
